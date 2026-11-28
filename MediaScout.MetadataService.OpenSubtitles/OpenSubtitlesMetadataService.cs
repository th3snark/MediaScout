using MediaScout.MetadataService.Common.Caching;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.MetadataService.OpenSubtitles.Serialization;
using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.OpenSubtitles
{
    public class OpenSubtitlesMetadataService : IOpenSubtitlesMetadataService
    {
        private readonly HttpClient _client;
        private readonly OpenSubtitlesMetadataServiceOptions _options;
        private readonly OpenSubtitlesMetadataServiceContext _context;
        private readonly FileMetadataCache? _cache;

        public OpenSubtitlesMetadataService(HttpClient client, IOptions<OpenSubtitlesMetadataServiceOptions> options, OpenSubtitlesMetadataServiceContext context)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _cache = _options.CacheEnabled ? new FileMetadataCache(_options.CacheDirectory) : null;

            // This client may be new while the signed-in session (kept in the singleton context) is not.
            ApplyAuthToken();
        }

        // The bearer token goes on every request once the user is signed in, so downloads count against that user's own quota.
        private void ApplyAuthToken()
        {
            _client.DefaultRequestHeaders.Authorization = string.IsNullOrEmpty(_context.AuthToken)
                ? null
                : new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _context.AuthToken);
        }

        // A login can name another host for the session (for example vip-api.opensubtitles.com). HttpClient.BaseAddress cannot
        // change once a request has been sent, so a relative path is turned into an absolute address on that host instead.
        private string Resolve(string requestUri)
        {
            if (string.IsNullOrEmpty(_context.BaseUrlOverride)
                || Uri.IsWellFormedUriString(requestUri, UriKind.Absolute)
                || !Uri.TryCreate($"https://{_context.BaseUrlOverride}/api/v1/", UriKind.Absolute, out Uri? overrideBase)
                || !IsOpenSubtitlesHost(overrideBase.Host))
            {
                return requestUri;
            }

            return new Uri(overrideBase, requestUri).ToString();
        }

        private static bool IsOpenSubtitlesHost(string host) =>
            host.Equals("opensubtitles.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".opensubtitles.com", StringComparison.OrdinalIgnoreCase);

        // Signs in when credentials are configured and no session exists yet. Without credentials the key alone is used
        // (OpenSubtitles allows a few anonymous downloads a day). A failed sign-in says so, instead of a bare HTTP code.
        private async Task EnsureSignedInAsync()
        {
            if (!string.IsNullOrEmpty(_context.AuthToken)
                || string.IsNullOrEmpty(_options.Username)
                || string.IsNullOrEmpty(_options.Password))
            {
                return;
            }

            try
            {
                await LoginAsync(_options.Username, _options.Password);
            }
            catch (HttpRequestException exception)
            {
                throw new HttpRequestException("OpenSubtitles sign-in failed. Check the username and password in Settings > Service Authentication.", exception);
            }
        }

        #region IMetadataServiceInformation

        public string Name => "OpenSubtitles API";

        public string Url => "https://opensubtitles.stoplight.io/docs/opensubtitles-api";

        public string Version => "1";

        #endregion

        private async Task<T> GetAsync<T>(string requestUri, CancellationToken cancellationToken = default)
        {
            using var httpResponseMessage = await _client.GetAsync(Resolve(requestUri), cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            return (await httpResponseMessage.Content.ReadFromJsonAsync<T>(JsonSerializerOptionsProvider.Options, cancellationToken))!;
        }

        private Task<T> GetAsync<T>(string path, Dictionary<string, string> queryParameters, CancellationToken cancellationToken = default)
        {
            var queryString = QueryStringHelper.Build(queryParameters);
            return GetAsync<T>($"{path}{queryString}", cancellationToken);
        }

        private async Task<T> GetCachedAsync<T>(string cacheKey, string requestUri, CancellationToken cancellationToken = default)
        {
            var jsonString = _cache != null
               ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration)
               : null;

            if (jsonString == null)
            {
                using var httpResponseMessage = await _client.GetAsync(Resolve(requestUri), cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

                if (_cache != null) await _cache.SaveAsync(cacheKey, jsonString);
            }

            return JsonSerializer.Deserialize<T>(jsonString, JsonSerializerOptionsProvider.Options)!;
        }

        private async Task<T> PostAsync<T>(string requestUri, object body, CancellationToken cancellationToken = default)
        {
            var content = new StringContent(
               JsonSerializer.Serialize(body, JsonSerializerOptionsProvider.Options),
               Encoding.UTF8,
               MediaTypeNames.Application.Json);

            using var httpResponseMessage = await _client.PostAsync(Resolve(requestUri), content, cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            return (await httpResponseMessage.Content.ReadFromJsonAsync<T>(JsonSerializerOptionsProvider.Options, cancellationToken))!;
        }

        public async Task<LoginResponse> LoginAsync(string username, string password)
        {
            var loginResponse = await PostAsync<LoginResponse>("login", new { username, password });

            _context.AuthToken = loginResponse.Token;
            _context.BaseUrlOverride = loginResponse.BaseUrl;
            ApplyAuthToken();

            return loginResponse;
        }

        public async Task<string?> RefreshTokenAsync()
        {
            if (string.IsNullOrEmpty(_options.Username) || string.IsNullOrEmpty(_options.Password))
            {
                // Anonymous usage - only the Api-Key header (set on every request in
                // IServiceCollectionExtensions) applies; there's no bearer token to refresh.
                return null;
            }

            var loginResponse = await LoginAsync(_options.Username, _options.Password);
            return loginResponse.Token;
        }

        public Task<SubtitleSearchResponse> SearchSubtitlesAsync(SubtitleSearchQuery query, CancellationToken cancellationToken = default)
        {
            if (query == null) throw new ArgumentNullException(nameof(query));

            var queryParameters = new Dictionary<string, string>();
            if (query.ImdbId != null) queryParameters.Add("imdb_id", query.ImdbId);
            if (query.TmdbId != null) queryParameters.Add("tmdb_id", query.TmdbId);
            if (query.ParentImdbId != null) queryParameters.Add("parent_imdb_id", query.ParentImdbId);
            if (query.ParentTmdbId != null) queryParameters.Add("parent_tmdb_id", query.ParentTmdbId);
            if (query.SeasonNumber != null) queryParameters.Add("season_number", query.SeasonNumber.Value.ToString());
            if (query.EpisodeNumber != null) queryParameters.Add("episode_number", query.EpisodeNumber.Value.ToString());
            if (query.Languages != null) queryParameters.Add("languages", query.Languages);
            if (query.Type != null) queryParameters.Add("type", query.Type);
            if (query.Query != null) queryParameters.Add("query", query.Query);
            if (query.MovieHash != null) queryParameters.Add("moviehash", query.MovieHash);

            var queryString = QueryStringHelper.Build(queryParameters);
            var cacheKey = $"{ComputeCacheKeyHash(queryString)}.search.json";

            return GetCachedAsync<SubtitleSearchResponse>(cacheKey, $"subtitles{queryString}", cancellationToken);
        }

        // Download links are single-use and count against the account's daily quota - never cached.
        public async Task<SubtitleDownloadResponse> DownloadSubtitleAsync(long fileId, CancellationToken cancellationToken = default)
        {
            await EnsureSignedInAsync();
            return await PostAsync<SubtitleDownloadResponse>("download", new { file_id = fileId }, cancellationToken);
        }

        // The Link from DownloadSubtitleAsync is already an absolute URL (a signed CDN link, not a
        // path under this client's BaseAddress) - HttpClient ignores BaseAddress for an absolute
        // request URI, so this reuses the same authenticated _client without any special-casing.
        public async Task<byte[]> DownloadSubtitleContentAsync(string link, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrEmpty(link)) throw new ArgumentException("Link must not be null or empty.", nameof(link));

            // This client sends the Api-Key (and the bearer token after a 401 retry) with every request, so the link
            // from a response is only followed when it stays on OpenSubtitles (or this client's own host) over https.
            if (!IsTrustedDownloadLink(link))
            {
                throw new HttpRequestException("The subtitle download link was not an https address on OpenSubtitles, so it was not followed.");
            }

            using var httpResponseMessage = await _client.GetAsync(link, cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            return await httpResponseMessage.Content.ReadAsByteArrayAsync(cancellationToken);
        }

        private bool IsTrustedDownloadLink(string link)
        {
            if (!Uri.TryCreate(link, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            string host = uri.Host;
            return host.Equals("opensubtitles.com", StringComparison.OrdinalIgnoreCase)
                || host.EndsWith(".opensubtitles.com", StringComparison.OrdinalIgnoreCase)
                || (_client.BaseAddress != null && host.Equals(_client.BaseAddress.Host, StringComparison.OrdinalIgnoreCase));
        }

        public async Task LogoutAsync(CancellationToken cancellationToken = default)
        {
            using var httpResponseMessage = await _client.DeleteAsync(Resolve("logout"), cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();
            _context.AuthToken = null;
            ApplyAuthToken();
        }

        // Never cached - remaining_downloads changes on every download.
        public async Task<UserInfo> GetUserInfoAsync(CancellationToken cancellationToken = default)
        {
            await EnsureSignedInAsync();
            var envelope = await GetAsync<DataEnvelope<UserInfo>>("infos/user", cancellationToken);
            return envelope.Data!;
        }

        public Task<SubtitleSearchResponse> GetPopularSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default) =>
           GetDiscoverAsync("discover/popular", languages, type, cancellationToken);

        public Task<SubtitleSearchResponse> GetLatestSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default) =>
           GetDiscoverAsync("discover/latest", languages, type, cancellationToken);

        public Task<SubtitleSearchResponse> GetMostDownloadedSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default) =>
           GetDiscoverAsync("discover/most_downloaded", languages, type, cancellationToken);

        // Deliberately not cached - unlike ordinary search, this is meant to surface fresh/trending
        // content each time it's called.
        private Task<SubtitleSearchResponse> GetDiscoverAsync(string path, string? languages, string? type, CancellationToken cancellationToken)
        {
            var queryParameters = new Dictionary<string, string>();
            if (languages != null) queryParameters.Add("languages", languages);
            if (type != null) queryParameters.Add("type", type);

            return GetAsync<SubtitleSearchResponse>(path, queryParameters, cancellationToken);
        }

        public async Task<IReadOnlyList<SubtitleComment>> GetSubtitleCommentsAsync(long subtitleId, CancellationToken cancellationToken = default)
        {
            var envelope = await GetAsync<DataEnvelope<List<SubtitleComment>>>($"subtitles/{subtitleId}/comments", cancellationToken);
            return envelope.Data!;
        }

        // Near-static reference data - cached like ordinary search results, under a fixed key.
        public async Task<IReadOnlyList<LanguageInfo>> GetLanguagesAsync(CancellationToken cancellationToken = default)
        {
            var envelope = await GetCachedAsync<DataEnvelope<List<LanguageInfo>>>("languages.json", "infos/languages", cancellationToken);
            return envelope.Data!;
        }

        public async Task<SubtitleFormats> GetFormatsAsync(CancellationToken cancellationToken = default)
        {
            var envelope = await GetCachedAsync<DataEnvelope<SubtitleFormats>>("formats.json", "infos/formats", cancellationToken);
            return envelope.Data!;
        }

        public async Task<IReadOnlyList<FeatureSearchResult>> SearchFeaturesAsync(string query, string? type = null, int? year = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string> { { "query", query } };
            if (type != null) queryParameters.Add("type", type);
            if (year.HasValue) queryParameters.Add("year", year.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);
            var cacheKey = $"{ComputeCacheKeyHash(queryString)}.features.json";

            var envelope = await GetCachedAsync<DataEnvelope<List<FeatureSearchResult>>>(cacheKey, $"features{queryString}", cancellationToken);
            return envelope.Data!;
        }

        private static string ComputeCacheKeyHash(string queryString)
        {
            var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(queryString));
            return Convert.ToHexString(hashBytes);
        }
    }
}
