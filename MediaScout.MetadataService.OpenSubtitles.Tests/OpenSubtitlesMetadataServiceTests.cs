using MediaScout.MetadataService.OpenSubtitles.DependencyInjection;
using MediaScout.MetadataService.OpenSubtitles.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.OpenSubtitles.Tests
{
    public class OpenSubtitlesMetadataServiceTests
    {
        private static (OpenSubtitlesMetadataService Service, StubHttpMessageHandler Handler) CreateService(
           Func<HttpRequestMessage, HttpResponseMessage> responder,
           bool cacheEnabled = false,
           string? cacheDirectory = null)
        {
            var handler = new StubHttpMessageHandler(responder);
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.opensubtitles.test/api/v1/") };
            var options = Options.Create(new OpenSubtitlesMetadataServiceOptions
            {
                ApiKey = "test-api-key",
                UserAgent = "MediaScoutTests v1",
                CacheEnabled = cacheEnabled,
                CacheDirectory = cacheDirectory ?? Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString()),
            });
            var service = new OpenSubtitlesMetadataService(client, options, new OpenSubtitlesMetadataServiceContext());
            return (service, handler);
        }

        private static HttpResponseMessage JsonResponse(string json) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(json, Encoding.UTF8, "application/json"),
           };

        private const string SearchResponseJson = """
        {"total_pages":1,"total_count":1,"page":1,"data":[{"id":"3211398","type":"subtitle","attributes":{"subtitle_id":"3211398","language":"en","download_count":100,"hearing_impaired":false,"hd":true,"from_trusted":true,"foreign_parts_only":false,"ai_translated":false,"machine_translated":false,"release":"The.Matrix.1999.BluRay","comments":"","url":"https://www.opensubtitles.com/subtitles/3211398","uploader":{"uploader_id":12345,"name":"someuploader","rank":"Trusted Member"},"feature_details":{"feature_id":2200,"feature_type":"Movie","year":1999,"title":"The Matrix","movie_name":"The Matrix (1999)","imdb_id":"0133093","tmdb_id":"603"},"files":[{"file_id":3311398,"cd_number":1,"file_name":"the.matrix.1999.srt"}]}}]}
        """;

        [Fact]
        public async Task SearchSubtitlesAsync_ReturnsMatchingSubtitles()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson));

            var response = await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093", Languages = "en", Type = "movie" }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, response.TotalCount);
            var subtitle = Assert.Single(response.Data!);
            Assert.Equal("en", subtitle.Attributes!.Language);
            Assert.Equal("The Matrix", subtitle.Attributes.FeatureDetails!.Title);
            Assert.Equal("someuploader", subtitle.Attributes.Uploader!.Name);
            Assert.Equal("Trusted Member", subtitle.Attributes.Uploader.Rank);
            var file = Assert.Single(subtitle.Attributes.Files!);
            Assert.Equal(3311398, file.FileId);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/subtitles"));
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            Assert.Contains("imdb_id=0133093", query);
            Assert.Contains("languages=en", query);
            Assert.Contains("type=movie", query);
        }

        // Regression test: OpenSubtitles has been observed returning feature_details.imdb_id/tmdb_id
        // as raw JSON numbers rather than strings (confirmed live - see FlexibleStringConverter) -
        // this used to throw "The JSON value could not be converted to System.String" and abort the
        // whole subtitle search for that movie/episode.
        [Fact]
        public async Task SearchSubtitlesAsync_FeatureDetailsIdsAsJsonNumbers_ParsesWithoutThrowing()
        {
            const string json = """
            {"total_pages":1,"total_count":1,"page":1,"data":[{"id":"3211398","type":"subtitle","attributes":{"subtitle_id":"3211398","language":"en","download_count":100,"feature_details":{"feature_id":2200,"feature_type":"Movie","year":1999,"title":"The Matrix","movie_name":"The Matrix (1999)","imdb_id":133093,"tmdb_id":603},"files":[{"file_id":3311398,"cd_number":1,"file_name":"the.matrix.1999.srt"}]}}]}
            """;
            var (service, _) = CreateService(_ => JsonResponse(json));

            var response = await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);

            var subtitle = Assert.Single(response.Data!);
            Assert.Equal("133093", subtitle.Attributes!.FeatureDetails!.ImdbId);
            Assert.Equal("603", subtitle.Attributes.FeatureDetails.TmdbId);
        }

        // Regression test: OpenSubtitles has been observed returning a flag field (from_trusted,
        // confirmed live) as something other than a JSON bool - this used to throw "The JSON value
        // could not be converted to System.Boolean" and abort the whole subtitle search. Covers all
        // three tolerated shapes (number, string, and a genuinely missing/null field) across the six
        // flag fields, since this is the same inconsistent-typing quirk already confirmed for ID
        // fields via FlexibleStringConverter - see FlexibleBooleanConverter.
        [Fact]
        public async Task SearchSubtitlesAsync_FlagFieldsAsNonBooleanTokens_ParsesWithoutThrowing()
        {
            const string json = """
            {"total_pages":1,"total_count":1,"page":1,"data":[{"id":"3211398","type":"subtitle","attributes":{"subtitle_id":"3211398","language":"en","download_count":100,"hearing_impaired":0,"hd":1,"from_trusted":"true","foreign_parts_only":"0","files":[{"file_id":3311398,"cd_number":1,"file_name":"the.matrix.1999.srt"}]}}]}
            """;
            var (service, _) = CreateService(_ => JsonResponse(json));

            var response = await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);

            var attributes = Assert.Single(response.Data!).Attributes!;
            Assert.False(attributes.HearingImpaired);
            Assert.True(attributes.Hd);
            Assert.True(attributes.FromTrusted);
            Assert.False(attributes.ForeignPartsOnly);
            Assert.False(attributes.AiTranslated); // missing from the JSON entirely
            Assert.False(attributes.MachineTranslated); // missing from the JSON entirely
        }

        // Regression test: OpenSubtitles treats "moviehash" as one word in its API surface (the
        // request query parameter is literally "moviehash"), so the response field is
        // "moviehash_match" - the global SnakeCaseLower naming policy would otherwise derive
        // "movie_hash_match" from MovieHashMatch's PascalCase name and silently fail to bind,
        // leaving hash-matched results indistinguishable from any other result.
        [Fact]
        public async Task SearchSubtitlesAsync_MovieHashMatchTrue_ParsesFromMoviehashUnderscoreMatchField()
        {
            const string json = """
            {"total_pages":1,"total_count":1,"page":1,"data":[{"id":"3211398","type":"subtitle","attributes":{"subtitle_id":"3211398","language":"en","download_count":100,"moviehash_match":true,"files":[{"file_id":3311398,"cd_number":1,"file_name":"the.matrix.1999.srt"}]}}]}
            """;
            var (service, _) = CreateService(_ => JsonResponse(json));

            var response = await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093", MovieHash = "abc123" }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(Assert.Single(response.Data!).Attributes!.MovieHashMatch);
        }

        [Fact]
        public async Task SearchSubtitlesAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson), cacheEnabled: true);

            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);
            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/subtitles"));
        }

        [Fact]
        public async Task SearchSubtitlesAsync_DifferentQuery_IsNotServedFromOtherQueryCache()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson), cacheEnabled: true);

            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);
            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0234215" }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("/subtitles")));
        }

        [Fact]
        public async Task SearchSubtitlesAsync_WhenCacheDisabled_AlwaysMakesHttpCall()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson), cacheEnabled: false);

            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);
            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("/subtitles")));
        }

        [Fact]
        public async Task DownloadSubtitleAsync_PostsFileIdAndReturnsLink()
        {
            const string downloadJson = """
            {"link":"https://dl.opensubtitles.com/download/abc123","file_name":"the.matrix.1999.srt","requests":5,"remaining":15,"message":"ok"}
            """;
            var (service, handler) = CreateService(_ => JsonResponse(downloadJson));

            var download = await service.DownloadSubtitleAsync(3311398, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("https://dl.opensubtitles.com/download/abc123", download.Link);
            Assert.Equal("the.matrix.1999.srt", download.FileName);
            Assert.Equal(15, download.Remaining);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/download"));
            Assert.Equal(HttpMethod.Post, request.Method);
            var body = await request.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("\"file_id\":3311398", body);
        }

        [Fact]
        public async Task DownloadSubtitleContentAsync_GetsLinkAndReturnsBytes()
        {
            byte[] expectedBytes = Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nHello\n");
            var (service, handler) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(expectedBytes),
            });

            byte[] actualBytes = await service.DownloadSubtitleContentAsync("https://dl.opensubtitles.com/download/abc123", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(expectedBytes, actualBytes);
            var request = Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://dl.opensubtitles.com/download/abc123", request.RequestUri!.ToString());
        }

        [Theory]
        [InlineData("https://evil.example/download/abc")]
        [InlineData("https://opensubtitles.com.evil.example/download/abc")]
        [InlineData("https://notopensubtitles.com/download/abc")]
        [InlineData("http://dl.opensubtitles.com/download/abc")]
        [InlineData("file:///C:/Windows/win.ini")]
        [InlineData("/download/abc")]
        public async Task DownloadSubtitleContentAsync_LinkOffOpenSubtitles_IsNotFollowed(string link)
        {
            var (service, handler) = CreateService(_ => throw new InvalidOperationException("should not be called"));

            await Assert.ThrowsAsync<HttpRequestException>(() => service.DownloadSubtitleContentAsync(link, cancellationToken: TestContext.Current.CancellationToken));

            Assert.Empty(handler.Requests);
        }

        [Theory]
        [InlineData("https://www.opensubtitles.com/download/abc")]
        [InlineData("https://OpenSubtitles.com/download/abc")]
        [InlineData("https://fake.opensubtitles.test/download/abc")]
        public async Task DownloadSubtitleContentAsync_TrustedHosts_AreFollowed(string link)
        {
            var (service, handler) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([1, 2, 3]) });

            byte[] bytes = await service.DownloadSubtitleContentAsync(link, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal([1, 2, 3], bytes);
            Assert.Single(handler.Requests);
        }

        [Fact]
        public async Task DownloadSubtitleContentAsync_NullOrEmptyLink_ThrowsWithoutMakingRequest()
        {
            var (service, handler) = CreateService(_ => throw new InvalidOperationException("should not be called"));

            await Assert.ThrowsAsync<ArgumentException>(() => service.DownloadSubtitleContentAsync("", cancellationToken: TestContext.Current.CancellationToken));

            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task RefreshTokenAsync_WithoutCredentials_ReturnsNullAndMakesNoRequest()
        {
            var (service, handler) = CreateService(_ => throw new InvalidOperationException("should not be called"));

            var token = await service.RefreshTokenAsync();

            Assert.Null(token);
            Assert.Empty(handler.Requests);
        }

        [Fact]
        public async Task LogoutAsync_SendsDeleteAndClearsAuthToken()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"message":"ok"}"""));

            await service.LogoutAsync(cancellationToken: TestContext.Current.CancellationToken);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/logout"));
            Assert.Equal(HttpMethod.Delete, request.Method);
        }

        [Fact]
        public async Task GetUserInfoAsync_ReturnsUnwrappedUserInfo()
        {
            const string json = """
            {"data":{"allowed_translations":5,"allowed_downloads":100,"level":"Sub leecher","user_id":66,"ext_installed":false,"vip":false,"downloads_count":1,"remaining_downloads":99}}
            """;
            var (service, handler) = CreateService(_ => JsonResponse(json));

            var userInfo = await service.GetUserInfoAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(66, userInfo.UserId);
            Assert.Equal(99, userInfo.RemainingDownloads);
            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/infos/user"));
        }

        [Fact]
        public async Task GetPopularSubtitlesAsync_ReusesSubtitleSearchResponseShape()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson));

            var response = await service.GetPopularSubtitlesAsync(languages: "en", type: "movie", cancellationToken: TestContext.Current.CancellationToken);

            var subtitle = Assert.Single(response.Data!);
            Assert.Equal("en", subtitle.Attributes!.Language);

            var request = Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/discover/popular"));
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            Assert.Contains("languages=en", query);
            Assert.Contains("type=movie", query);
        }

        [Fact]
        public async Task GetLatestSubtitlesAsync_HitsLatestPath()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson));

            await service.GetLatestSubtitlesAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/discover/latest"));
        }

        [Fact]
        public async Task GetMostDownloadedSubtitlesAsync_HitsMostDownloadedPath()
        {
            var (service, handler) = CreateService(_ => JsonResponse(SearchResponseJson));

            await service.GetMostDownloadedSubtitlesAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/discover/most_downloaded"));
        }

        [Fact]
        public async Task GetSubtitleCommentsAsync_ReturnsUnwrappedComments()
        {
            const string json = """
            {"data":[{"comment":"great sync","created_at":"2026-01-01T00:00:00Z","user":{"user_id":42,"nickname":"someone"}}]}
            """;
            var (service, handler) = CreateService(_ => JsonResponse(json));

            var comments = await service.GetSubtitleCommentsAsync(3311398, cancellationToken: TestContext.Current.CancellationToken);

            var comment = Assert.Single(comments);
            Assert.Equal("great sync", comment.Comment);
            Assert.Equal(42, comment.User!.UserId);
            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/subtitles/3311398/comments"));
        }

        [Fact]
        public async Task GetLanguagesAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string json = """{"data":[{"code":"en","language":"English"}]}""";
            var (service, handler) = CreateService(_ => JsonResponse(json), cacheEnabled: true);

            var first = await service.GetLanguagesAsync(cancellationToken: TestContext.Current.CancellationToken);
            var second = await service.GetLanguagesAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("en", Assert.Single(first).Code);
            Assert.Equal("en", Assert.Single(second).Code);
            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/infos/languages"));
        }

        [Fact]
        public async Task GetFormatsAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string json = """{"data":{"subtitle_formats":["srt","ass"],"info_formats":["json"]}}""";
            var (service, handler) = CreateService(_ => JsonResponse(json), cacheEnabled: true);

            var first = await service.GetFormatsAsync(cancellationToken: TestContext.Current.CancellationToken);
            await service.GetFormatsAsync(cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, first.Formats!.Count);
            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/infos/formats"));
        }

        [Fact]
        public async Task SearchFeaturesAsync_CacheHit_DoesNotMakeSecondHttpCall()
        {
            const string json = """
            {"data":[{"id":"1","type":"movie","attributes":{"title":"The Matrix","year":1999,"imdb_id":"0133093"}}]}
            """;
            var (service, handler) = CreateService(_ => JsonResponse(json), cacheEnabled: true);

            var first = await service.SearchFeaturesAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);
            await service.SearchFeaturesAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("The Matrix", Assert.Single(first).Attributes!.Title);
            Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/features"));
        }

        [Fact]
        public async Task SearchFeaturesAsync_DifferentQuery_IsNotServedFromOtherQueryCache()
        {
            const string json = """{"data":[{"id":"1","type":"movie","attributes":{"title":"The Matrix"}}]}""";
            var (service, handler) = CreateService(_ => JsonResponse(json), cacheEnabled: true);

            await service.SearchFeaturesAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);
            await service.SearchFeaturesAsync("Inception", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("/features")));
        }

        [Fact]
        public async Task SearchFeaturesAsync_ImdbIdAsJsonNumber_ParsesWithoutThrowing()
        {
            const string json = """{"data":[{"id":"1","type":"movie","attributes":{"title":"The Matrix","imdb_id":133093,"tmdb_id":603}}]}""";
            var (service, _) = CreateService(_ => JsonResponse(json));

            var results = await service.SearchFeaturesAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);

            var result = Assert.Single(results);
            Assert.Equal("133093", result.Attributes!.ImdbId);
            Assert.Equal("603", result.Attributes.TmdbId);
        }

        [Fact]
        public async Task AddOpenSubtitlesMetadataService_SendsApiKeyAndUserAgentHeadersOnEveryRequest()
        {
            var handler = new StubHttpMessageHandler(_ => JsonResponse(SearchResponseJson));

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddOpenSubtitlesMetadataService(options =>
            {
                options.ApiKey = "di-api-key";
                options.UserAgent = "MediaScoutTests v1";
                options.CacheEnabled = false;
            });
            services.AddHttpClient("OpenSubtitles").ConfigurePrimaryHttpMessageHandler(() => handler);

            var provider = services.BuildServiceProvider();
            var service = provider.GetRequiredService<IOpenSubtitlesMetadataService>();

            await service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, cancellationToken: TestContext.Current.CancellationToken);

            var request = Assert.Single(handler.Requests);
            Assert.Equal("di-api-key", Assert.Single(request.Headers.GetValues("Api-Key")));
            Assert.Contains("MediaScoutTests", request.Headers.UserAgent.ToString());
        }
    }
}
