using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.Common.Caching;
using MediaScout.MetadataService.TVDB.v4.Extensions;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.MetadataService.TVDB.v4.Serialization;
using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TVDB.v4
{
    public class TVDBMetadataService : ITVDBMetadataService
    {
        private readonly HttpClient _client;
        private readonly TVDBMetadataServiceOptions _options;
        private readonly TVDBMetadataServiceContext _context;
        private readonly FileMetadataCache? _cache;
        private readonly FileMetadataCache? _specVersionCache;
        private readonly ILogger<TVDBMetadataService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public TVDBMetadataService(HttpClient client, IOptions<TVDBMetadataServiceOptions> options, TVDBMetadataServiceContext context, ILogger<TVDBMetadataService> logger, IHttpClientFactory httpClientFactory)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _cache = _options.CacheEnabled ? new FileMetadataCache(_options.CacheDirectory, _logger) : null;
            _specVersionCache = _options.CacheEnabled ? new FileMetadataCache(_options.SpecVersionCacheDirectory, _logger) : null;
        }

        #region IMetadataServiceInformation

        public string Name => "TVDB API V4";

        public string Url => "https://app.swaggerhub.com/apis-docs/thetvdb/tvdb-api_v_4";

        public string Version => "4";

        // Hardcoded literal - bump manually when TVDB's published OpenAPI spec is deliberately
        // re-verified against (see GetLatestApiSpecVersionAsync below for the live counterpart).
        public string BuiltAgainstApiVersion => "4.7.10";

        #endregion

        private const string SpecVersionCacheKey = "tvdb-api-spec-version.json";
        private static readonly Uri TVDBOpenApiSpecUri = new("https://raw.githubusercontent.com/thetvdb/v4-api/main/docs/swagger.yml");

        // TVDB's spec is YAML-only, and we need exactly one scalar (info.version) near the top of a
        // large spec file we don't otherwise consume - a regex anchored on the "version:" key line is
        // far cheaper than adding a YAML parser dependency for that. Both spec-version checks already
        // degrade gracefully to "Unable to check" on any parse/format drift by design, so a brittle
        // regex here is an acceptable, intentional tradeoff, not an oversight.
        private static readonly Regex SwaggerVersionRegex = new(
            @"^\s*version:\s*[""']?([0-9]+(?:\.[0-9]+){1,3})[""']?\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        public async Task<ApiSpecVersionInfo> GetLatestApiSpecVersionAsync(bool forceRefresh = false)
        {
            Task<ApiSpecVersionInfo> specVersionTask;
            lock (_context.LatestApiSpecVersionLock)
            {
                if (forceRefresh) _context.LatestApiSpecVersion = null;
                _context.LatestApiSpecVersion ??= FetchLatestApiSpecVersionAsync(forceRefresh);
                specVersionTask = _context.LatestApiSpecVersion;
            }

            try
            {
                return await specVersionTask.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "TVDB API spec version check failed; clearing cached task so the next call retries live.");
                lock (_context.LatestApiSpecVersionLock)
                {
                    if (_context.LatestApiSpecVersion == specVersionTask)
                    {
                        _context.LatestApiSpecVersion = null;
                    }
                }
                return ApiSpecVersionInfo.Failed(ex.Message, DateTimeOffset.UtcNow);
            }
        }

        private async Task<ApiSpecVersionInfo> FetchLatestApiSpecVersionAsync(bool forceRefresh)
        {
            if (!forceRefresh && _specVersionCache != null)
            {
                var cachedJson = await _specVersionCache.GetIfFreshAsync(SpecVersionCacheKey, _options.CacheDuration);
                if (cachedJson != null)
                {
                    var cachedResult = TryParseSpecVersionCache(cachedJson);
                    if (cachedResult != null) return cachedResult;
                }
            }

            try
            {
                var docsClient = _httpClientFactory.CreateClient("TVDBDocsClient");
                var httpResponseMessage = await docsClient.GetAsync(TVDBOpenApiSpecUri);
                httpResponseMessage.EnsureSuccessStatusCode();

                var yamlText = await httpResponseMessage.Content.ReadAsStringAsync();
                var match = SwaggerVersionRegex.Match(yamlText);
                if (!match.Success)
                {
                    return ApiSpecVersionInfo.Failed("Unable to check.", DateTimeOffset.UtcNow);
                }

                var result = ApiSpecVersionInfo.Succeeded(match.Groups[1].Value, DateTimeOffset.UtcNow);

                if (_specVersionCache != null)
                {
                    await _specVersionCache.SaveAsync(SpecVersionCacheKey, JsonSerializer.Serialize(result));
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "TVDB OpenAPI spec fetch/parse failed.");
                return ApiSpecVersionInfo.Failed("Unable to check.", DateTimeOffset.UtcNow);
            }
        }

        private static ApiSpecVersionInfo? TryParseSpecVersionCache(string json)
        {
            try { return JsonSerializer.Deserialize<ApiSpecVersionInfo>(json); }
            catch (JsonException) { return null; }
        }

        /// <summary>
        /// TVDB v4 can return a 2xx response whose envelope itself reports failure (Status != "success")
        /// or whose Data is simply missing/null - EnsureSuccessStatusCode() doesn't catch either case.
        /// Throwing here, with the request and reported status, keeps that failure diagnosable at its
        /// actual source instead of surfacing as a bare NullReferenceException somewhere downstream.
        /// </summary>
        private T UnwrapData<T>(TVDBResponse<T>? tvdbResponse, string requestUri)
        {
            if (tvdbResponse == null || tvdbResponse.Data == null)
            {
                string message = $"TVDB v4 request to \"{requestUri}\" returned no data (status: {tvdbResponse?.Status ?? "unknown"}).";
                _logger.LogWarning(message);
                throw new MetadataServiceResponseException(message);
            }

            return tvdbResponse.Data!;
        }

        private async Task<T> GetAsync<T>(string requestUri, CancellationToken cancellationToken = default)
        {
            using var httpResponseMessage = await _client.GetAsync(requestUri, cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            var tvdbResponse = await httpResponseMessage.Content.ReadFromJsonAsync<TVDBResponse<T>>(JsonSerializerOptionsProvider.Options, cancellationToken);
            return UnwrapData(tvdbResponse, requestUri);
        }

        private Task<T> GetAsync<T>(string path, Dictionary<string, string> queryParameters, CancellationToken cancellationToken = default)
        {
            var queryString = QueryStringHelper.Build(queryParameters);
            return GetAsync<T>($"{path}{queryString}", cancellationToken);
        }

        private async Task<T> GetCachedAsync<T>(string cacheKey, string requestUri, bool forceRefresh, CancellationToken cancellationToken = default)
        {
            var cachedJson = (!forceRefresh && _cache != null)
               ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration)
               : null;

            if (cachedJson != null)
            {
                try
                {
                    var cachedResponse = JsonSerializer.Deserialize<TVDBResponse<T>>(cachedJson, JsonSerializerOptionsProvider.Options);
                    return UnwrapData(cachedResponse, requestUri);
                }
                catch (JsonException ex)
                {
                    // A corrupt cache entry is a miss, not a failure for the next 14 days.
                    _logger.LogWarning(ex, "Cached TVDB response \"{CacheKey}\" could not be parsed; refetching live.", cacheKey);
                }
            }

            using var httpResponseMessage = await _client.GetAsync(requestUri, cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            var jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

            var tvdbResponse = JsonSerializer.Deserialize<TVDBResponse<T>>(jsonString, JsonSerializerOptionsProvider.Options);
            var data = UnwrapData(tvdbResponse, requestUri);

            // Only a response that parsed and unwrapped is worth caching.
            if (_cache != null) await _cache.SaveAsync(cacheKey, jsonString);

            return data;
        }

        public async Task<string> LoginAsync(string apiKey, string pin)
        {
            var content = new StringContent(
                  JsonSerializer.Serialize(new { apikey = apiKey, pin = pin }),
                  Encoding.UTF8,
                  MediaTypeNames.Application.Json);

            using var httpResponseMessage = await _client.PostAsync("v4/login", content);
            httpResponseMessage.EnsureSuccessStatusCode();

            var jsonString = await httpResponseMessage.Content.ReadAsStringAsync();
            using JsonDocument jsonDocument = JsonDocument.Parse(jsonString);

            // Read defensively rather than via bare GetProperty (which throws an opaque
            // KeyNotFoundException on a missing key) - this runs inside the 401-retry handler
            // (see DependencyInjection/IServiceCollectionExtensions.cs), so an unexpected response
            // shape here would otherwise surface as an unhandled failure for every TVDB call, not
            // just login.
            if (!jsonDocument.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object ||
                !data.TryGetProperty("token", out var token) || token.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException($"TVDB login response did not contain the expected data.token field: {jsonString}");
            }

            return token.GetString()!;
        }

        public async Task<string> RefreshTokenAsync()
        {
            var accessToken = await LoginAsync(_options.ApiKey!, _options.Pin!);
            _context.AuthToken = accessToken;
            return accessToken;
        }

        public async Task<IEnumerable<SearchResult>> SearchAsync(
           string? q = null,
           string? type = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (q != null) queryParameters.Add("q", q);
            if (type != null) queryParameters.Add("type", type);

            return await GetAsync<List<SearchResult>>("v4/search", queryParameters, cancellationToken);
        }

        public Task<IEnumerable<SearchResult>> SearchAsync(string? q, string? type, int limit, CancellationToken cancellationToken = default) =>
            SearchAsync(q, type, limit, null, cancellationToken);

        public async Task<IEnumerable<SearchResult>> SearchAsync(string? q, string? type, int limit, string? year, CancellationToken cancellationToken = default)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

            var queryParameters = new Dictionary<string, string>();
            if (q != null) queryParameters.Add("q", q);
            if (type != null) queryParameters.Add("type", type);
            queryParameters.Add("limit", limit.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(year)) queryParameters.Add("year", year.Trim());

            return await GetAsync<List<SearchResult>>("v4/search", queryParameters, cancellationToken);
        }

        public Task<Series> GetSeriesByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Series>($"v4/series/{id}", cancellationToken);

        public Task<SeriesExtended> GetSeriesExtendedByIdAsync(long id, bool forceRefresh = false, bool includeTranslations = false, CancellationToken cancellationToken = default)
        {
            // meta=translations bundles name/overview translations into this same response
            // (SeriesExtended.Translations), letting callers who need a localized title/overview
            // avoid a second HTTP round-trip via GetSeriesTranslationByIdAndLanguageAsync. Uses a
            // distinct cache key so a pre-existing cache entry written before this parameter existed
            // (with no Translations populated) is never served in place of the richer payload.
            string cacheKey = includeTranslations ? $"{id}.series-extended.translations.json" : $"{id}.series-extended.json";
            string requestUri = includeTranslations ? $"v4/series/{id}/extended?meta=translations" : $"v4/series/{id}/extended";
            return GetCachedAsync<SeriesExtended>(cacheKey, requestUri, forceRefresh, cancellationToken);
        }

        public Task<SeriesEpisodes> GetSeriesEpisodesByIdAsync(string tvdbId, string seasonType = "default", bool forceRefresh = false, CancellationToken cancellationToken = default) =>
           GetPaginatedSeriesEpisodesAsync($"{tvdbId}.episodes.{seasonType}.json", $"v4/series/{tvdbId}/episodes/{seasonType}", forceRefresh, cancellationToken);

        public Task<SeriesEpisodes> GetAllSeriesEpisodesByIdAndLanguageAsync(string tvdbId, string seasonType, string language, bool forceRefresh = false, CancellationToken cancellationToken = default) =>
           GetPaginatedSeriesEpisodesAsync($"{tvdbId}.episodes.{seasonType}.{language}.json", $"v4/series/{tvdbId}/episodes/{seasonType}/{language}", forceRefresh, cancellationToken);

        public async Task<SeriesEpisodes> GetSeriesEpisodesByIdAndLanguageAsync(string tvdbId, string seasonType, string language, int page = 0, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string> { { "page", page.ToString() } };
            var seriesEpisodes = await GetAsync<SeriesEpisodes>($"v4/series/{tvdbId}/episodes/{seasonType}/{language}", queryParameters, cancellationToken);
            return seriesEpisodes.CompleteImagePaths()!;
        }

        private async Task<SeriesEpisodes> GetPaginatedSeriesEpisodesAsync(string cacheKey, string requestUri, bool forceRefresh, CancellationToken cancellationToken = default)
        {
            var cachedJson = (!forceRefresh && _cache != null)
               ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration)
               : null;

            if (cachedJson != null)
            {
                var cachedResponse = JsonSerializer.Deserialize<TVDBResponse<SeriesEpisodes>>(cachedJson, JsonSerializerOptionsProvider.Options);
                return UnwrapData(cachedResponse, $"{cacheKey} (cache)").CompleteImagePaths()!;
            }

            // TheTVDB paginates this endpoint (500 episodes/page), so long-running series need every
            // page fetched and merged or their later seasons silently go missing.
            var episodes = new List<Episode>();
            Series? series = null;
            string? pageUri = requestUri;

            while (!string.IsNullOrEmpty(pageUri))
            {
                using var httpResponseMessage = await _client.GetAsync(pageUri, cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                var pageJson = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);
                var tvdbResponse = JsonSerializer.Deserialize<TVDBResponse<SeriesEpisodes>>(pageJson, JsonSerializerOptionsProvider.Options);
                var pageData = UnwrapData(tvdbResponse, pageUri);

                series ??= pageData.Series;
                if (pageData.Episodes != null) episodes.AddRange(pageData.Episodes);

                pageUri = tvdbResponse!.Links?.Next;
            }

            var merged = new SeriesEpisodes { Series = series, Episodes = episodes }.CompleteImagePaths()!;

            if (_cache != null)
            {
                var mergedJson = JsonSerializer.Serialize(new TVDBResponse<SeriesEpisodes> { Data = merged }, JsonSerializerOptionsProvider.Options);
                await _cache.SaveAsync(cacheKey, mergedJson);
            }

            return merged;
        }

        public async Task<Episode> GetEpisodeByIdAsync(long id, CancellationToken cancellationToken = default) => (await GetAsync<Episode>($"v4/episodes/{id}", cancellationToken)).CompleteImagePath()!;

        public async Task<EpisodeExtended> GetEpisodeExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => (EpisodeExtended)(await GetAsync<EpisodeExtended>($"v4/episodes/{id}/extended", cancellationToken)).CompleteImagePath()!;

        public Task<Translation> GetEpisodesTranslationByIdAndLanguageAsync(long episodeId, string language = "eng", CancellationToken cancellationToken = default) =>
           GetAsync<Translation>($"v4/episodes/{episodeId}/translations/{language}", cancellationToken);

        public async Task<IEnumerable<Episode>> GetEpisodesAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Episode>>("v4/episodes", queryParameters, cancellationToken);
        }

        public Task<Movie> GetMovieByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Movie>($"v4/movies/{id}", cancellationToken);

        public Task<MovieExtended> GetMovieExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<MovieExtended>($"v4/movies/{id}/extended", cancellationToken);

        public Task<Translation> GetMovieTranslationByIdAndLanguageAsync(long movieId, string language = "eng", CancellationToken cancellationToken = default) =>
           GetAsync<Translation>($"v4/movies/{movieId}/translations/{language}", cancellationToken);

        public async Task<IEnumerable<Movie>> GetMoviesAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Movie>>("v4/movies", queryParameters, cancellationToken);
        }

        public Task<Movie> GetMovieBySlugAsync(string slug, CancellationToken cancellationToken = default) => GetAsync<Movie>($"v4/movies/slug/{slug}", cancellationToken);

        public async Task<IEnumerable<Movie>> GetMoviesFilterAsync(string country, string lang, int? company = null, int? contentRating = null, int? genre = null, string? sort = null, int? status = null, int? year = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
         {
            { "country", country },
            { "lang", lang },
         };
            if (company.HasValue) queryParameters.Add("company", company.Value.ToString());
            if (contentRating.HasValue) queryParameters.Add("contentRating", contentRating.Value.ToString());
            if (genre.HasValue) queryParameters.Add("genre", genre.Value.ToString());
            if (sort != null) queryParameters.Add("sort", sort);
            if (status.HasValue) queryParameters.Add("status", status.Value.ToString());
            if (year.HasValue) queryParameters.Add("year", year.Value.ToString());

            return await GetAsync<List<Movie>>("v4/movies/filter", queryParameters, cancellationToken);
        }

        public async Task<IEnumerable<Status>> GetMovieStatusesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<Status>>("v4/movies/statuses", cancellationToken);

        public async Task<IEnumerable<Series>> GetSeriesAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Series>>("v4/series", queryParameters, cancellationToken);
        }

        public Task<Series> GetSeriesBySlugAsync(string slug, CancellationToken cancellationToken = default) => GetAsync<Series>($"v4/series/slug/{slug}", cancellationToken);

        public async Task<IEnumerable<Series>> GetSeriesFilterAsync(string country, string lang, int? company = null, int? contentRating = null, int? genre = null, string? sort = null, string? sortType = null, int? status = null, int? year = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
         {
            { "country", country },
            { "lang", lang },
         };
            if (company.HasValue) queryParameters.Add("company", company.Value.ToString());
            if (contentRating.HasValue) queryParameters.Add("contentRating", contentRating.Value.ToString());
            if (genre.HasValue) queryParameters.Add("genre", genre.Value.ToString());
            if (sort != null) queryParameters.Add("sort", sort);
            if (sortType != null) queryParameters.Add("sortType", sortType);
            if (status.HasValue) queryParameters.Add("status", status.Value.ToString());
            if (year.HasValue) queryParameters.Add("year", year.Value.ToString());

            return await GetAsync<List<Series>>("v4/series/filter", queryParameters, cancellationToken);
        }

        public async Task<IEnumerable<Status>> GetSeriesStatusesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<Status>>("v4/series/statuses", cancellationToken);

        public Task<SeriesExtended> GetSeriesArtworksByIdAsync(long id, string? lang = null, int? type = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (lang != null) queryParameters.Add("lang", lang);
            if (type.HasValue) queryParameters.Add("type", type.Value.ToString());

            return GetAsync<SeriesExtended>($"v4/series/{id}/artworks", queryParameters, cancellationToken);
        }

        public Task<Series> GetSeriesNextAiredByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Series>($"v4/series/{id}/nextAired", cancellationToken);

        public Task<Translation> GetSeriesTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default) =>
           GetAsync<Translation>($"v4/series/{id}/translations/{language}", cancellationToken);

        public async Task<IEnumerable<Season>> GetSeasonsAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Season>>("v4/seasons", queryParameters, cancellationToken);
        }

        public Task<Season> GetSeasonByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Season>($"v4/seasons/{id}", cancellationToken);

        public Task<SeasonExtended> GetSeasonExtendedByIdAsync(long id, bool forceRefresh = false, CancellationToken cancellationToken = default) =>
           GetCachedAsync<SeasonExtended>($"{id}.season-extended.json", $"v4/seasons/{id}/extended", forceRefresh, cancellationToken);

        public async Task<IEnumerable<SeasonType>> GetSeasonTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<SeasonType>>("v4/seasons/types", cancellationToken);

        public Task<Translation> GetSeasonTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default) =>
           GetAsync<Translation>($"v4/seasons/{id}/translations/{language}", cancellationToken);

        public Task<Artwork> GetArtworkByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Artwork>($"v4/artwork/{id}", cancellationToken);

        public Task<Artwork> GetArtworkExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Artwork>($"v4/artwork/{id}/extended", cancellationToken);

        public async Task<IEnumerable<ArtworkStatus>> GetArtworkStatusesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<ArtworkStatus>>("v4/artwork/statuses", cancellationToken);

        public async Task<IEnumerable<ArtworkType>> GetArtworkTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<ArtworkType>>("v4/artwork/types", cancellationToken);

        public Task<Character> GetCharacterByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Character>($"v4/characters/{id}", cancellationToken);

        public async Task<IEnumerable<Company>> GetCompaniesAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Company>>("v4/companies", queryParameters, cancellationToken);
        }

        public async Task<IEnumerable<CompanyType>> GetCompanyTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<CompanyType>>("v4/companies/types", cancellationToken);

        public Task<Company> GetCompanyByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Company>($"v4/companies/{id}", cancellationToken);

        public async Task<IEnumerable<ContentRating>> GetContentRatingsAsync(CancellationToken cancellationToken = default) => await GetAsync<List<ContentRating>>("v4/content/ratings", cancellationToken);

        public async Task<IEnumerable<Country>> GetCountriesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<Country>>("v4/countries", cancellationToken);

        public async Task<IEnumerable<Gender>> GetGendersAsync(CancellationToken cancellationToken = default) => await GetAsync<List<Gender>>("v4/genders", cancellationToken);

        public async Task<IEnumerable<Genre>> GetGenresAsync(CancellationToken cancellationToken = default) => await GetAsync<List<Genre>>("v4/genres", cancellationToken);

        public Task<Genre> GetGenreByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Genre>($"v4/genres/{id}", cancellationToken);

        public async Task<IEnumerable<InspirationType>> GetInspirationTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<InspirationType>>("v4/inspiration/types", cancellationToken);

        public async Task<IEnumerable<Language>> GetLanguagesAsync(CancellationToken cancellationToken = default) =>
           await GetCachedAsync<List<Language>>("languages.json", "v4/languages", forceRefresh: false, cancellationToken);

        public async Task<IEnumerable<SourceType>> GetSourceTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<SourceType>>("v4/sources/types", cancellationToken);

        public async Task<IEnumerable<AwardBaseRecord>> GetAwardsAsync(CancellationToken cancellationToken = default) => await GetAsync<List<AwardBaseRecord>>("v4/awards", cancellationToken);

        public Task<AwardBaseRecord> GetAwardByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<AwardBaseRecord>($"v4/awards/{id}", cancellationToken);

        public Task<AwardExtendedRecord> GetAwardExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<AwardExtendedRecord>($"v4/awards/{id}/extended", cancellationToken);

        public Task<AwardCategoryBaseRecord> GetAwardCategoryByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<AwardCategoryBaseRecord>($"v4/awards/categories/{id}", cancellationToken);

        public Task<AwardCategoryExtendedRecord> GetAwardCategoryExtendedByIdAsync(long id, CancellationToken cancellationToken = default) =>
           GetAsync<AwardCategoryExtendedRecord>($"v4/awards/categories/{id}/extended", cancellationToken);

        public async Task<IEnumerable<Model.List>> GetListsAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<Model.List>>("v4/lists", queryParameters, cancellationToken);
        }

        public Task<Model.List> GetListByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<Model.List>($"v4/lists/{id}", cancellationToken);

        public Task<Model.List> GetListBySlugAsync(string slug, CancellationToken cancellationToken = default) => GetAsync<Model.List>($"v4/lists/slug/{slug}", cancellationToken);

        public Task<ListExtended> GetListExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<ListExtended>($"v4/lists/{id}/extended", cancellationToken);

        public async Task<IEnumerable<Translation>> GetListTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default) =>
           await GetAsync<List<Translation>>($"v4/lists/{id}/translations/{language}", cancellationToken);

        public async Task<IEnumerable<PeopleBaseRecord>> GetPeopleAsync(int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<PeopleBaseRecord>>("v4/people", queryParameters, cancellationToken);
        }

        public Task<PeopleBaseRecord> GetPersonByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<PeopleBaseRecord>($"v4/people/{id}", cancellationToken);

        public Task<PeopleExtendedRecord> GetPersonExtendedByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<PeopleExtendedRecord>($"v4/people/{id}/extended", cancellationToken);

        public Task<Translation> GetPersonTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default) =>
           GetAsync<Translation>($"v4/people/{id}/translations/{language}", cancellationToken);

        public async Task<IEnumerable<PeopleType>> GetPeopleTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<PeopleType>>("v4/people/types", cancellationToken);

        public async Task<IEnumerable<SearchByRemoteIdResult>> GetSearchResultsByRemoteIdAsync(string remoteId, CancellationToken cancellationToken = default) =>
           await GetAsync<List<SearchByRemoteIdResult>>($"v4/search/remoteid/{remoteId}", cancellationToken);

        public async Task<IEnumerable<EntityType>> GetEntityTypesAsync(CancellationToken cancellationToken = default) => await GetAsync<List<EntityType>>("v4/entities", cancellationToken);

        public async Task<IEnumerable<EntityUpdate>> GetUpdatesAsync(long since, string? type = null, string? action = null, int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string> { { "since", since.ToString() } };
            if (type != null) queryParameters.Add("type", type);
            if (action != null) queryParameters.Add("action", action);
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            return await GetAsync<List<EntityUpdate>>("v4/updates", queryParameters, cancellationToken);
        }

        public Task<UserInfo> GetUserInfoAsync(CancellationToken cancellationToken = default) => GetAsync<UserInfo>("v4/user", cancellationToken);

        public Task<UserInfo> GetUserInfoByIdAsync(long id, CancellationToken cancellationToken = default) => GetAsync<UserInfo>($"v4/user/{id}", cancellationToken);

        public Task<Favorites> GetUserFavoritesAsync(CancellationToken cancellationToken = default) => GetAsync<Favorites>("v4/user/favorites", cancellationToken);

        public async Task CreateUserFavoriteAsync(FavoriteRecord favorite, CancellationToken cancellationToken = default)
        {
            var content = new StringContent(
                  JsonSerializer.Serialize(favorite, JsonSerializerOptionsProvider.Options),
                  Encoding.UTF8,
                  MediaTypeNames.Application.Json);

            using var httpResponseMessage = await _client.PostAsync("v4/user/favorites", content, cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();
        }
    }
}
