using MediaScout.MetadataService.TVDB.v4;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests.V4
{
    public class TVDBMetadataServiceV4Tests
    {
        private static (TVDBMetadataService Service, StubHttpMessageHandler Handler) CreateService(
           Func<HttpRequestMessage, HttpResponseMessage> responder,
           bool cacheEnabled = false,
           string? cacheDirectory = null,
           Func<HttpRequestMessage, HttpResponseMessage>? docsResponder = null,
           Action<StubHttpMessageHandler>? captureDocsHandler = null)
        {
            var handler = new StubHttpMessageHandler(responder);
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tvdb-v4.test/") };
            var resolvedCacheDirectory = cacheDirectory ?? Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var options = Options.Create(new TVDBMetadataServiceOptions
            {
                ApiKey = "test-api-key",
                Pin = "1234",
                CacheEnabled = cacheEnabled,
                CacheDirectory = resolvedCacheDirectory,
                SpecVersionCacheDirectory = resolvedCacheDirectory,
            });

            // None of the series/episode-shaped tests below ever call GetLatestApiSpecVersionAsync, so
            // the default docs responder throws loudly if it's ever unexpectedly hit. Spec-version
            // tests (SpecVersionCheckTests.cs) pass their own docsResponder/captureDocsHandler.
            var docsHandler = new StubHttpMessageHandler(docsResponder ?? (_ => throw new InvalidOperationException("Docs client should not be called in this test.")));
            captureDocsHandler?.Invoke(docsHandler);
            var docsClient = new HttpClient(docsHandler);
            var httpClientFactory = new StubHttpClientFactory(name => name switch
            {
                "TVDBDocsClient" => docsClient,
                _ => throw new InvalidOperationException($"Unexpected HttpClient name: {name}"),
            });

            var service = new TVDBMetadataService(client, options, new TVDBMetadataServiceContext(), NullLogger<TVDBMetadataService>.Instance, httpClientFactory);
            return (service, handler);
        }

        private static HttpResponseMessage JsonResponse(string json) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(json, Encoding.UTF8, "application/json"),
           };

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesByIdAsync_ReturnsSeries_ForGameOfThrones()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones"}}"""));

            var series = await service.GetSeriesByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(121361, series.Id);
            Assert.Equal("Game of Thrones", series.Name);
            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v4/series/121361", request.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchAsync_BuildsQueryString_AndDeserializesAliasesAndNameTranslated()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":[{"tvdb_id":"246121","name":"Bron/Broen","aliases":["The Bridge"],"name_translated":"The Bridge","type":"series"}]}"""));

            var results = await service.SearchAsync("The Bridge", "series", cancellationToken: TestContext.Current.CancellationToken);

            var result = Assert.Single(results);
            Assert.Equal("246121", result.TvdbId);
            Assert.Equal("Bron/Broen", result.Name);
            Assert.Equal("The Bridge", result.NameTranslated);
            Assert.Contains("The Bridge", result.Aliases!);

            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v4/search", request.RequestUri!.AbsolutePath);
            string decodedQuery = Uri.UnescapeDataString(request.RequestUri!.Query);
            Assert.Contains("q=The Bridge", decodedQuery);
            Assert.Contains("type=series", decodedQuery);
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchAsync_WithALimit_SendsItAlongsideTheQueryAndType()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":[{"tvdb_id":"252019","name":"Bron (2011)","type":"series"}]}"""));

            var results = await service.SearchAsync("The Bridge", "series", 200, TestContext.Current.CancellationToken);

            Assert.Equal("252019", Assert.Single(results).TvdbId);
            string decodedQuery = Uri.UnescapeDataString(Assert.Single(handler.Requests).RequestUri!.Query);
            Assert.Contains("q=The Bridge", decodedQuery);
            Assert.Contains("type=series", decodedQuery);
            Assert.Contains("limit=200", decodedQuery);
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchAsync_WithoutALimit_LeavesItOutSoTvdbUsesItsOwnDefault()
        {
            var (service, handler) = CreateService(request => JsonResponse("""{"status":"success","data":[]}"""));

            await service.SearchAsync("The Bridge", "series", cancellationToken: TestContext.Current.CancellationToken);

            Assert.DoesNotContain("limit=", Uri.UnescapeDataString(Assert.Single(handler.Requests).RequestUri!.Query));
        }

        [Fact]
        public async System.Threading.Tasks.Task SearchAsync_WithAYear_SendsItAsTvdbsYearFilter()
        {
            var (service, handler) = CreateService(request => JsonResponse("""{"status":"success","data":[]}"""));

            await service.SearchAsync("The Bridge", "series", 200, " 2011 ", TestContext.Current.CancellationToken);

            string decodedQuery = Uri.UnescapeDataString(Assert.Single(handler.Requests).RequestUri!.Query);
            Assert.Contains("limit=200", decodedQuery);
            Assert.Contains("year=2011", decodedQuery);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async System.Threading.Tasks.Task SearchAsync_WithABlankYear_LeavesTheFilterOut(string? year)
        {
            var (service, handler) = CreateService(request => JsonResponse("""{"status":"success","data":[]}"""));

            await service.SearchAsync("The Bridge", "series", 200, year, TestContext.Current.CancellationToken);

            Assert.DoesNotContain("year=", Uri.UnescapeDataString(Assert.Single(handler.Requests).RequestUri!.Query));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public async System.Threading.Tasks.Task SearchAsync_WithALimitBelowOne_IsRejectedBeforeAnyRequest(int limit)
        {
            var (service, handler) = CreateService(request => JsonResponse("""{"status":"success","data":[]}"""));

            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.SearchAsync("The Bridge", "series", limit, TestContext.Current.CancellationToken));

            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesBySlugAsync_ReturnsSeries_ForBronBroen()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":246121,"name":"Bron/Broen","slug":"bron-broen"}}"""));

            var series = await service.GetSeriesBySlugAsync("bron-broen", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(246121, series.Id);
            Assert.Equal("bron-broen", series.Slug);
            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v4/series/slug/bron-broen", request.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetEpisodeByIdAsync_ReturnsEpisode()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":6794892,"name":"Winter Is Coming"}}"""));

            var episode = await service.GetEpisodeByIdAsync(6794892, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(6794892, episode.Id);
            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v4/episodes/6794892", request.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLanguagesAsync_ReturnsLanguages()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":[{"id":"spa","name":"Spanish","nativeName":"Español","shortCode":"es"}]}"""));

            var languages = await service.GetLanguagesAsync(cancellationToken: TestContext.Current.CancellationToken);

            var language = Assert.Single(languages);
            Assert.Equal("es", language.ShortCode);
            var request = Assert.Single(handler.Requests);
            Assert.Equal("/v4/languages", request.RequestUri!.AbsolutePath);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLanguagesAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":[{"id":"eng","name":"English","nativeName":"English","shortCode":"en"}]}"""), cacheEnabled: true);

            await service.GetLanguagesAsync(cancellationToken: TestContext.Current.CancellationToken);
            await service.GetLanguagesAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesExtendedByIdAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones"}}"""), cacheEnabled: true);

            await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesExtendedByIdAsync_IncludeTranslationsTrue_RequestsMetaTranslationsAndUsesDistinctCacheKey()
        {
            var (service, handler) = CreateService(request =>
               request.RequestUri!.Query.Contains("meta=translations")
                  ? JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones","translations":{"nameTranslations":[{"language":"eng","name":"Game of Thrones"}]}}}""")
                  : JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones"}}"""),
               cacheEnabled: true);

            var plain = await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);
            var withTranslations = await service.GetSeriesExtendedByIdAsync(121361, includeTranslations: true, cancellationToken: TestContext.Current.CancellationToken);

            // Distinct cache keys mean this is a second HTTP call, not served from the plain entry's cache.
            Assert.Equal(2, handler.Requests.Count);
            Assert.EndsWith("meta=translations", handler.Requests[1].RequestUri!.Query, StringComparison.Ordinal);
            Assert.DoesNotContain("meta=translations", handler.Requests[0].RequestUri!.ToString());
            Assert.Null(plain.Translations);
            Assert.NotNull(withTranslations.Translations);

            // Re-requesting with includeTranslations: true again should hit its own cache entry, not re-fetch.
            await service.GetSeriesExtendedByIdAsync(121361, includeTranslations: true, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal(2, handler.Requests.Count);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesEpisodesByIdAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"episodes":[]}}"""), cacheEnabled: true);

            await service.GetSeriesEpisodesByIdAsync("121361", cancellationToken: TestContext.Current.CancellationToken);
            await service.GetSeriesEpisodesByIdAsync("121361", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesEpisodesByIdAsync_MultiplePages_MergesAllEpisodesAndFetchesEachPageOnce()
        {
            var (service, handler) = CreateService(request =>
            {
                if (request.RequestUri!.Query.Contains("page=1"))
                {
                    return JsonResponse("""{"status":"success","data":{"episodes":[{"id":2,"name":"Episode Two","runtime":45}]}}""");
                }

                return JsonResponse("""{"status":"success","data":{"episodes":[{"id":1,"name":"Episode One","runtime":50}]},"links":{"next":"https://fake.tvdb-v4.test/v4/series/121361/episodes/default?page=1"}}""");
            }, cacheEnabled: true);

            // Episode.Runtime is a non-null int? field - deliberately populated here so merging exercises
            // the cache-write serialization path (a null int? never invokes the custom converter's Write).
            var seriesEpisodes = await service.GetSeriesEpisodesByIdAsync("121361", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Collection(seriesEpisodes.Episodes!,
               episode => { Assert.Equal(1, episode.Id); Assert.Equal(50, episode.Runtime); },
               episode => { Assert.Equal(2, episode.Id); Assert.Equal(45, episode.Runtime); });

            // Second call should be served entirely from the merged cache entry - no further HTTP calls.
            var cachedSeriesEpisodes = await service.GetSeriesEpisodesByIdAsync("121361", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Collection(cachedSeriesEpisodes.Episodes!,
               episode => { Assert.Equal(1, episode.Id); Assert.Equal(50, episode.Runtime); },
               episode => { Assert.Equal(2, episode.Id); Assert.Equal(45, episode.Runtime); });
        }

        [Fact]
        public async System.Threading.Tasks.Task GetAllSeriesEpisodesByIdAndLanguageAsync_MultiplePages_MergesAllEpisodesAndFetchesEachPageOnce()
        {
            var (service, handler) = CreateService(request =>
            {
                if (request.RequestUri!.AbsolutePath.EndsWith("/episodes/default/deu") && request.RequestUri!.Query.Contains("page=1"))
                {
                    return JsonResponse("""{"status":"success","data":{"episodes":[{"id":2,"name":"Episode Zwei"}]}}""");
                }

                return JsonResponse("""{"status":"success","data":{"episodes":[{"id":1,"name":"Episode Eins"}]},"links":{"next":"https://fake.tvdb-v4.test/v4/series/121361/episodes/default/deu?page=1"}}""");
            }, cacheEnabled: true);

            var seriesEpisodes = await service.GetAllSeriesEpisodesByIdAndLanguageAsync("121361", "default", "deu", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Collection(seriesEpisodes.Episodes!,
               episode => { Assert.Equal(1, episode.Id); Assert.Equal("Episode Eins", episode.Name); },
               episode => { Assert.Equal(2, episode.Id); Assert.Equal("Episode Zwei", episode.Name); });
        }

        [Fact]
        public async System.Threading.Tasks.Task GetAllSeriesEpisodesByIdAndLanguageAsync_UsesLanguageSpecificCacheKey_DoesNotCollideWithDefaultLanguage()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"episodes":[]}}"""), cacheEnabled: true);

            await service.GetSeriesEpisodesByIdAsync("121361", cancellationToken: TestContext.Current.CancellationToken);
            await service.GetAllSeriesEpisodesByIdAndLanguageAsync("121361", "default", "deu", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesEpisodesByIdAsync_HostRelativeImagePath_IsRewrittenToAbsoluteUrl()
        {
            var (service, _) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"episodes":[{"id":1,"name":"The End","image":"/banners/episodes/71326/42357.jpg"}]}}"""));

            var seriesEpisodes = await service.GetSeriesEpisodesByIdAsync("71326", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("https://artworks.thetvdb.com/banners/episodes/71326/42357.jpg", Assert.Single(seriesEpisodes.Episodes!).Image);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesEpisodesByIdAsync_CacheHitWithStaleRelativeImagePath_IsStillRewrittenToAbsoluteUrl()
        {
            // A cache entry written before this fix stores the raw, host-relative path TVDB returns -
            // the rewrite must apply on the cache-hit path too, not just on a fresh HTTP fetch.
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"episodes":[{"id":1,"name":"The End","image":"/banners/episodes/71326/42357.jpg"}]}}"""), cacheEnabled: true);

            await service.GetSeriesEpisodesByIdAsync("71326", cancellationToken: TestContext.Current.CancellationToken);
            var cached = await service.GetSeriesEpisodesByIdAsync("71326", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests);
            Assert.Equal("https://artworks.thetvdb.com/banners/episodes/71326/42357.jpg", Assert.Single(cached.Episodes!).Image);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeasonExtendedByIdAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":1,"name":"Season 1"}}"""), cacheEnabled: true);

            await service.GetSeasonExtendedByIdAsync(1, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetSeasonExtendedByIdAsync(1, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesExtendedByIdAsync_TtlExpired_RefetchesAndOverwritesFile()
        {
            var callCount = 0;
            var cacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var (service, handler) = CreateService(request =>
            {
                callCount++;
                var name = callCount == 1 ? "Game of Thrones" : "Game of Thrones (Updated)";
                return JsonResponse("{\"status\":\"success\",\"data\":{\"id\":121361,\"name\":\"" + name + "\"}}");
            }, cacheEnabled: true, cacheDirectory: cacheDirectory);

            var first = await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);
            Assert.Equal("Game of Thrones", first.Name);

            var cacheFile = Path.Combine(cacheDirectory, "121361.series-extended.json");
            Assert.True(File.Exists(cacheFile));
            File.SetLastWriteTimeUtc(cacheFile, DateTime.UtcNow - TimeSpan.FromDays(15));

            var second = await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
            Assert.Equal("Game of Thrones (Updated)", second.Name);
            Assert.Contains("Updated", await File.ReadAllTextAsync(cacheFile, TestContext.Current.CancellationToken));
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesExtendedByIdAsync_ForceRefreshTrue_BypassesFreshCache()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones"}}"""), cacheEnabled: true);

            await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetSeriesExtendedByIdAsync(121361, forceRefresh: true, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetSeriesExtendedByIdAsync_WhenCacheDisabled_AlwaysMakesHttpCall()
        {
            var (service, handler) = CreateService(request =>
               JsonResponse("""{"status":"success","data":{"id":121361,"name":"Game of Thrones"}}"""), cacheEnabled: false);

            await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);
            await service.GetSeriesExtendedByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
        }
    }
}
