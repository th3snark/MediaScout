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
    // OpenSubtitles' terms: one application key, and each user signs in with their own account so downloads use that user's quota.
    public class OpenSubtitlesSignInTests
    {
        private const string LoginJson = """{"user":{"allowed_downloads":20},"token":"jwt-token-1","status":200,"base_url":"api.opensubtitles.com"}""";
        private const string DownloadJson = """{"link":"https://dl.opensubtitles.com/download/abc123","file_name":"a.srt","requests":1,"remaining":19,"message":"ok"}""";

        private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

        private static OpenSubtitlesMetadataService CreateService(
            StubHttpMessageHandler handler,
            OpenSubtitlesMetadataServiceContext context,
            string? username = "alice",
            string? password = "secret")
        {
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.opensubtitles.com/api/v1/") };
            var options = Options.Create(new OpenSubtitlesMetadataServiceOptions
            {
                ApiKey = "app-key",
                UserAgent = "MediaScoutTests v1",
                Username = username,
                Password = password,
                CacheEnabled = false,
                CacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString()),
            });
            return new OpenSubtitlesMetadataService(client, options, context);
        }

        private static HttpResponseMessage Respond(HttpRequestMessage request, string loginJson = LoginJson) =>
            request.RequestUri!.AbsolutePath.EndsWith("/login") ? Json(loginJson) : Json(DownloadJson);

        [Fact]
        public async Task ADownload_SignsInFirst_AndSendsTheUsersToken()
        {
            StubHttpMessageHandler handler = new(request => Respond(request));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext());

            await service.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken);

            Assert.Equal(2, handler.Requests.Count);
            Assert.EndsWith("/login", handler.Requests[0].RequestUri!.AbsolutePath);
            string loginBody = await handler.Requests[0].Content!.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("\"username\":\"alice\"", loginBody);
            Assert.Contains("\"password\":\"secret\"", loginBody);

            HttpRequestMessage download = handler.Requests[1];
            Assert.EndsWith("/download", download.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", download.Headers.Authorization?.Scheme);
            Assert.Equal("jwt-token-1", download.Headers.Authorization?.Parameter);
        }

        [Fact]
        public async Task SeveralDownloads_SignInOnce()
        {
            StubHttpMessageHandler handler = new(request => Respond(request));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext());

            await service.DownloadSubtitleAsync(1, TestContext.Current.CancellationToken);
            await service.DownloadSubtitleAsync(2, TestContext.Current.CancellationToken);
            await service.DownloadSubtitleAsync(3, TestContext.Current.CancellationToken);

            Assert.Equal(1, handler.Requests.Count(r => r.RequestUri!.AbsolutePath.EndsWith("/login")));
            Assert.All(handler.Requests.Where(r => r.RequestUri!.AbsolutePath.EndsWith("/download")),
                r => Assert.Equal("jwt-token-1", r.Headers.Authorization?.Parameter));
        }

        [Fact]
        public async Task ANewClient_ForAnAlreadySignedInSession_SendsTheTokenWithoutSigningInAgain()
        {
            var context = new OpenSubtitlesMetadataServiceContext();
            StubHttpMessageHandler first = new(request => Respond(request));
            await CreateService(first, context).DownloadSubtitleAsync(1, TestContext.Current.CancellationToken);

            StubHttpMessageHandler second = new(request => Respond(request));
            await CreateService(second, context).DownloadSubtitleAsync(2, TestContext.Current.CancellationToken);

            HttpRequestMessage only = Assert.Single(second.Requests);
            Assert.EndsWith("/download", only.RequestUri!.AbsolutePath);
            Assert.Equal("jwt-token-1", only.Headers.Authorization?.Parameter);
        }

        [Fact]
        public async Task WithoutAnAccount_NothingSignsIn_AndNoTokenIsSent()
        {
            StubHttpMessageHandler handler = new(request => Respond(request));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext(), username: null, password: null);

            await service.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken);

            HttpRequestMessage only = Assert.Single(handler.Requests);
            Assert.EndsWith("/download", only.RequestUri!.AbsolutePath);
            Assert.Null(only.Headers.Authorization);
        }

        [Fact]
        public async Task AWrongPassword_SaysSoAndNeverAttemptsTheDownload()
        {
            StubHttpMessageHandler handler = new(request => Json("""{"message":"You cannot consume this service"}""", HttpStatusCode.Unauthorized));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext());

            HttpRequestException exception = await Assert.ThrowsAsync<HttpRequestException>(() => service.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken));

            Assert.Contains("sign-in failed", exception.Message);
            Assert.DoesNotContain(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/download"));
        }

        [Fact]
        public async Task ALoginThatNamesAnotherOpenSubtitlesHost_IsFollowedWithoutChangingTheClient()
        {
            const string vipLogin = """{"token":"jwt-vip","status":200,"base_url":"vip-api.opensubtitles.com"}""";
            StubHttpMessageHandler handler = new(request => Respond(request, vipLogin));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext());

            await service.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken);

            Assert.Equal("api.opensubtitles.com", handler.Requests[0].RequestUri!.Host);
            Assert.Equal("vip-api.opensubtitles.com", handler.Requests[1].RequestUri!.Host);
            Assert.EndsWith("/api/v1/download", handler.Requests[1].RequestUri!.AbsolutePath);
        }

        [Theory]
        [InlineData("evil.example.com")]
        [InlineData("opensubtitles.com.evil.example")]
        public async Task ALoginThatNamesAHostOutsideOpenSubtitles_IsIgnored(string host)
        {
            string login = $$"""{"token":"jwt-x","status":200,"base_url":"{{host}}"}""";
            StubHttpMessageHandler handler = new(request => Respond(request, login));
            var service = CreateService(handler, new OpenSubtitlesMetadataServiceContext());

            await service.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken);

            Assert.Equal("api.opensubtitles.com", handler.Requests[1].RequestUri!.Host);
        }

        [Fact]
        public async Task LoggingOut_StopsSendingTheToken()
        {
            StubHttpMessageHandler handler = new(request => request.Method == HttpMethod.Delete ? Json("""{"message":"ok"}""") : Respond(request));
            var context = new OpenSubtitlesMetadataServiceContext
            {
                AuthToken = "jwt-token-1"
            };
            var signedIn = CreateService(handler, context, username: null, password: null);

            await signedIn.LogoutAsync(TestContext.Current.CancellationToken);
            await signedIn.DownloadSubtitleAsync(42, TestContext.Current.CancellationToken);

            Assert.Null(handler.Requests.Last().Headers.Authorization);
        }
    }
}
