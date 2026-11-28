using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests.V4
{
    public class TVDBAuthorizationHandlerTests
    {
        private static async Task<HttpRequestMessage> SendAsync(string? token, string url, string? existingToken = null)
        {
            StubHttpMessageHandler stub = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
            TVDBAuthorizationHandler handler = new(new TVDBMetadataServiceContext { AuthToken = token }) { InnerHandler = stub };
            using HttpMessageInvoker invoker = new(handler);
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            if (existingToken != null)
            {
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", existingToken);
            }

            await invoker.SendAsync(request, default);
            return stub.Requests[0];
        }

        [Fact]
        public async Task SendsTheStoredToken()
        {
            HttpRequestMessage sent = await SendAsync("abc", "https://fake.tvdb-v4.test/v4/series/1");

            Assert.Equal("Bearer", sent.Headers.Authorization?.Scheme);
            Assert.Equal("abc", sent.Headers.Authorization?.Parameter);
        }

        [Fact]
        public async Task SendsNothingBeforeTheFirstLogin()
        {
            Assert.Null((await SendAsync(null, "https://fake.tvdb-v4.test/v4/series/1")).Headers.Authorization);
        }

        [Fact]
        public async Task LeavesTheLoginRequestAlone()
        {
            Assert.Null((await SendAsync("abc", "https://fake.tvdb-v4.test/v4/login")).Headers.Authorization);
        }

        [Fact]
        public async Task KeepsAnExplicitTokenSetByTheRetryPolicy()
        {
            HttpRequestMessage sent = await SendAsync("stale", "https://fake.tvdb-v4.test/v4/series/1", existingToken: "fresh");

            Assert.Equal("fresh", sent.Headers.Authorization?.Parameter);
        }
    }
}
