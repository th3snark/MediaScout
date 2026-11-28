using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.Common.Caching;
using MediaScout.MetadataService.TMDB.v3.Extensions;
using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v3
{
    public class TMDBMetadataService : ITMDBMetadataService
    {
        private readonly HttpClient _client;
        private readonly TMDBMetadataServiceOptions _options;
        private readonly TMDBMetadataServiceContext _context;
        private readonly FileMetadataCache? _cache;
        private readonly FileMetadataCache? _specVersionCache;
        private readonly ILogger<TMDBMetadataService> _logger;
        private readonly IHttpClientFactory _httpClientFactory;

        public TMDBMetadataService(HttpClient client, IOptions<TMDBMetadataServiceOptions> options, TMDBMetadataServiceContext context, ILogger<TMDBMetadataService> logger, IHttpClientFactory httpClientFactory)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
            _cache = _options.CacheEnabled ? new FileMetadataCache(_options.CacheDirectory, _logger) : null;
            _specVersionCache = _options.CacheEnabled ? new FileMetadataCache(_options.SpecVersionCacheDirectory, _logger) : null;
        }

        private static string NormalizeLanguage(string? language) => string.IsNullOrEmpty(language) ? "default" : language;


        #region IMetadataServiceInformation

        public string Name => "The Movie Database (TMDb) API";

        public string Url => "https://developers.themoviedb.org/3";

        public string Version => "3";

        // Hardcoded literal - bump manually when TMDB's published OpenAPI spec is deliberately
        // re-verified against (see GetLatestApiSpecVersionAsync below for the live counterpart).
        // Unlike TVDB, TMDB's official spec (https://developer.themoviedb.org/openapi/tmdb-api.json)
        // only publishes its major API version here ("3") rather than a granular revision number -
        // confirmed live, so this intentionally matches the coarser granularity actually available.
        public string BuiltAgainstApiVersion => "3";

        #endregion

        private const string SpecVersionCacheKey = "tmdb-api-spec-version.json";
        private static readonly Uri TMDBOpenApiSpecUri = new("https://developer.themoviedb.org/openapi/tmdb-api.json");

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
                _logger.LogWarning(ex, "TMDB API spec version check failed; clearing cached task so the next call retries live.");
                lock (_context.LatestApiSpecVersionLock)
                {
                    if (_context.LatestApiSpecVersion == specVersionTask)
                    {
                        _context.LatestApiSpecVersion = null;
                    }
                }
                // Unlike ImageConfiguration (whose failure must propagate - image URLs can't be built
                // without it), this is a best-effort UI feature: degrade to a Failed() result instead
                // of throwing, so a dialog opening this check never crashes/blocks on it.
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
                var docsClient = _httpClientFactory.CreateClient("TMDBDocsClient");
                var httpResponseMessage = await docsClient.GetAsync(TMDBOpenApiSpecUri);
                httpResponseMessage.EnsureSuccessStatusCode();

                using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync());
                var version = jsonDocument.RootElement.GetProperty("info").GetProperty("version").GetString();

                var result = ApiSpecVersionInfo.Succeeded(version!, DateTimeOffset.UtcNow);

                if (_specVersionCache != null)
                {
                    await _specVersionCache.SaveAsync(SpecVersionCacheKey, JsonSerializer.Serialize(result));
                }

                return result;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "TMDB OpenAPI spec fetch/parse failed.");
                return ApiSpecVersionInfo.Failed("Unable to check.", DateTimeOffset.UtcNow);
            }
        }

        private static ApiSpecVersionInfo? TryParseSpecVersionCache(string json)
        {
            try { return JsonSerializer.Deserialize<ApiSpecVersionInfo>(json); }
            catch (JsonException) { return null; }
        }

        private async Task<ImagesConfiguration> GetImageConfigurationAsync()
        {
            Task<ImagesConfiguration> configurationTask;
            lock (_context.ImageConfigurationLock)
            {
                _context.ImageConfiguration ??= FetchImageConfigurationAsync();
                configurationTask = _context.ImageConfiguration;
            }

            try
            {
                return await configurationTask.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Don't let a transient failure poison the singleton context forever - clear it (if
                // nobody else already replaced it with a fresh attempt) so the next call retries live
                // instead of replaying this same stale exception indefinitely.
                _logger.LogWarning(ex, "TMDB image configuration fetch failed; clearing cached task so the next call retries live.");
                lock (_context.ImageConfigurationLock)
                {
                    if (_context.ImageConfiguration == configurationTask)
                    {
                        _context.ImageConfiguration = null;
                    }
                }
                throw;
            }
        }

        private async Task<ImagesConfiguration> FetchImageConfigurationAsync()
        {
            using var httpResponseMessage = await _client.GetAsync("3/configuration");
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync());
            return jsonDocument.RootElement.ToImagesConfigurationModel();
        }

        public async Task<Page<MovieSummary>> SearchMovieAsync(string query, int? year = null, string? language = null, bool? includeAdult = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
         {
            { "query", query },
         };
            if (year.HasValue) queryParameters.Add("year", year.Value.ToString());
            if (language != null) queryParameters.Add("language", language);
            if (includeAdult.HasValue) queryParameters.Add("include_adult", includeAdult.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/search/movie{queryString}", cancellationToken);

            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var rootElement = jsonDocument.RootElement;

            var pageNumber = rootElement.GetProperty("page").GetInt32();
            var totalResults = rootElement.GetProperty("total_results").GetInt32();
            var totalPages = rootElement.GetProperty("total_pages").GetInt32();

            var results = rootElement.GetProperty("results");
            var movieSummaryModels = (from m in results.EnumerateArray()
                                      select m.ToMovieSummaryModel()).ToList();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                foreach (var movieSummary in movieSummaryModels)
                {
                    movieSummary.CompleteImagePaths(imageConfiguration);
                }
            }

            var page = new Page<MovieSummary>
            {
                PageNumber = pageNumber,
                TotalResults = totalResults,
                TotalPages = totalPages,
                Results = movieSummaryModels,
            };

            return page;
        }

        // Only a body that is well-formed JSON is worth caching - otherwise a truncated or HTML error
        // page that came back with a 200 would be served from disk for the whole cache duration.
        private static bool IsValidJson(string json)
        {
            try
            {
                using JsonDocument _ = JsonDocument.Parse(json);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        public async Task<Movie> GetMovieByIdAsync(int id, string? language = null, CancellationToken cancellationToken = default)
        {
            var cacheKey = $"{id}.movie.{NormalizeLanguage(language)}.json";
            var jsonString = _cache != null ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration) : null;

            if (jsonString == null)
            {
                var queryParameters = new Dictionary<string, string> { { "append_to_response", "alternative_titles" } };

                if (language != null) { queryParameters.Add("language", language); }

                var queryString = QueryStringHelper.Build(queryParameters);

                using var httpResponseMessage = await _client.GetAsync($"3/movie/{id}{queryString}", cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

                if (_cache != null && IsValidJson(jsonString)) await _cache.SaveAsync(cacheKey, jsonString);
            }

            using JsonDocument jsonDocument = JsonDocument.Parse(jsonString);
            var rootElement = jsonDocument.RootElement;

            var movie = rootElement.ToMovieModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                movie.CompleteImagePaths(imageConfiguration);
            }

            return movie;
        }

        public async Task<FindResults> FindByExternalIdAsync(string externalId, string externalSource, string? language = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string> { { "external_source", externalSource } };
            if (language != null) queryParameters.Add("language", language);

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/find/{Uri.EscapeDataString(externalId)}{queryString}", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var rootElement = jsonDocument.RootElement;

            var movies = rootElement.TryGetProperty("movie_results", out var movieResults) && movieResults.ValueKind == JsonValueKind.Array
                ? movieResults.EnumerateArray().Select(movie => movie.ToMovieSummaryModel()).ToList()
                : [];
            var shows = rootElement.TryGetProperty("tv_results", out var tvResults) && tvResults.ValueKind == JsonValueKind.Array
                ? tvResults.EnumerateArray().Select(show => show.ToTVShowSummaryModel()).ToList()
                : [];

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                movies.ForEach(movie => movie.CompleteImagePaths(imageConfiguration));
                shows.ForEach(show => show.CompleteImagePaths(imageConfiguration));
            }

            return new FindResults { MovieResults = movies, TVResults = shows };
        }

        public async Task<Page<TVShowSummary>> SearchTVShowAsync(string query, int? firstAirDateYear = null, string? language = null, bool? includeAdult = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
         {
            { "query", query},
         };

            if (firstAirDateYear.HasValue) queryParameters.Add("first_air_date_year", firstAirDateYear.Value.ToString());
            if (language != null) queryParameters.Add("language", language);
            if (includeAdult.HasValue) queryParameters.Add("include_adult", includeAdult.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/search/tv{queryString}", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var rootElement = jsonDocument.RootElement;

            var pageNumber = rootElement.GetProperty("page").GetInt32();
            var totalResults = rootElement.GetProperty("total_results").GetInt32();
            var totalPages = rootElement.GetProperty("total_pages").GetInt32();

            var results = rootElement.GetProperty("results");
            var tvShowSummaryModels = (from tvShowSummary in results.EnumerateArray()
                                       select tvShowSummary.ToTVShowSummaryModel()).ToList();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                foreach (var tvShowSummary in tvShowSummaryModels)
                {
                    tvShowSummary.CompleteImagePaths(imageConfiguration);
                }
            }

            var page = new Page<TVShowSummary>
            {
                PageNumber = pageNumber,
                TotalResults = totalResults,
                TotalPages = totalPages,
                Results = tvShowSummaryModels,
            };

            return page;
        }

        public async Task<TVShow> GetTVShowByIdAsync(int id, string? language = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();

            if (language != null) queryParameters.Add("language", language);

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/tv/{id}{queryString}", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var rootElement = jsonDocument.RootElement;

            var tvShow = rootElement.ToTVShowModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                tvShow.CompleteImagePaths(imageConfiguration);
            }

            return tvShow;
        }

        public async Task<Credits> GetMovieCreditsAsync(int movieId, string? language = null, CancellationToken cancellationToken = default)
        {
            var cacheKey = $"{movieId}.credits.{NormalizeLanguage(language)}.json";
            var jsonString = _cache != null ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration) : null;

            if (jsonString == null)
            {
                var queryParameters = new Dictionary<string, string>();
                if (language != null) queryParameters.Add("language", language);

                var queryString = QueryStringHelper.Build(queryParameters);

                using var httpResponseMessage = await _client.GetAsync($"3/movie/{movieId}/credits{queryString}", cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

                if (_cache != null && IsValidJson(jsonString)) await _cache.SaveAsync(cacheKey, jsonString);
            }

            using JsonDocument jsonDocument = JsonDocument.Parse(jsonString);
            var credits = jsonDocument.RootElement.ToCreditsModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                credits.CompleteImagePaths(imageConfiguration);
            }

            return credits;
        }

        public async Task<AggregateCredits> GetTvAggregateCreditsAsync(int tvId, string? language = null, CancellationToken cancellationToken = default)
        {
            var cacheKey = $"{tvId}.tv-aggregate-credits.{NormalizeLanguage(language)}.json";
            var jsonString = _cache != null ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration) : null;

            if (jsonString == null)
            {
                var queryParameters = new Dictionary<string, string>();
                if (language != null) queryParameters.Add("language", language);

                var queryString = QueryStringHelper.Build(queryParameters);

                using var httpResponseMessage = await _client.GetAsync($"3/tv/{tvId}/aggregate_credits{queryString}", cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

                if (_cache != null && IsValidJson(jsonString)) await _cache.SaveAsync(cacheKey, jsonString);
            }

            using JsonDocument jsonDocument = JsonDocument.Parse(jsonString);
            var credits = jsonDocument.RootElement.ToAggregateCreditsModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                credits.CompleteImagePaths(imageConfiguration);
            }

            return credits;
        }

        public async Task<MovieImages> GetMovieImagesAsync(int movieId, CancellationToken cancellationToken = default)
        {
            var cacheKey = $"{movieId}.images.json";
            var jsonString = _cache != null ? await _cache.GetIfFreshAsync(cacheKey, _options.CacheDuration) : null;

            if (jsonString == null)
            {
                using var httpResponseMessage = await _client.GetAsync($"3/movie/{movieId}/images", cancellationToken);
                httpResponseMessage.EnsureSuccessStatusCode();

                jsonString = await httpResponseMessage.Content.ReadAsStringAsync(cancellationToken);

                if (_cache != null && IsValidJson(jsonString)) await _cache.SaveAsync(cacheKey, jsonString);
            }

            using JsonDocument jsonDocument = JsonDocument.Parse(jsonString);
            var movieImages = jsonDocument.RootElement.ToMovieImagesModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                movieImages.CompleteImagePaths(imageConfiguration);
            }

            return movieImages;
        }

        public async Task<Page<Person>> SearchPersonAsync(string query, bool? includeAdult = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
         {
            { "query", query },
         };
            if (includeAdult.HasValue) queryParameters.Add("include_adult", includeAdult.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/search/person{queryString}", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var rootElement = jsonDocument.RootElement;

            var pageNumber = rootElement.GetProperty("page").GetInt32();
            var totalResults = rootElement.GetProperty("total_results").GetInt32();
            var totalPages = rootElement.GetProperty("total_pages").GetInt32();

            var results = rootElement.GetProperty("results");
            var personModels = (from p in results.EnumerateArray()
                                select p.ToPersonModel()).ToList();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                foreach (var person in personModels)
                {
                    person.CompleteImagePaths(imageConfiguration);
                }
            }

            return new Page<Person>
            {
                PageNumber = pageNumber,
                TotalResults = totalResults,
                TotalPages = totalPages,
                Results = personModels,
            };
        }

        public async Task<Person> GetPersonByIdAsync(int personId, string? language = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (language != null) queryParameters.Add("language", language);

            var queryString = QueryStringHelper.Build(queryParameters);

            using var httpResponseMessage = await _client.GetAsync($"3/person/{personId}{queryString}", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var person = jsonDocument.RootElement.ToPersonModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                person.CompleteImagePaths(imageConfiguration);
            }

            return person;
        }

        public async Task<PersonImages> GetPersonImagesAsync(int personId, CancellationToken cancellationToken = default)
        {
            using var httpResponseMessage = await _client.GetAsync($"3/person/{personId}/images", cancellationToken);
            httpResponseMessage.EnsureSuccessStatusCode();

            using var jsonDocument = await JsonDocument.ParseAsync(await httpResponseMessage.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var personImages = jsonDocument.RootElement.ToPersonImagesModel();

            if (_options.AutoCompleteImagePaths)
            {
                var imageConfiguration = await GetImageConfigurationAsync().WaitAsync(cancellationToken);
                personImages.CompleteImagePaths(imageConfiguration);
            }

            return personImages;
        }
    }
}
