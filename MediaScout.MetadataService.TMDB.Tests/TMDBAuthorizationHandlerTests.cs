using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests
{
    public class TMDBAuthorizationHandlerTests
    {
        private static async Task<HttpRequestMessage> SendAsync(string? configuredToken, string? contextToken = null, string? existingToken = null)
        {
            IConfiguration configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Services:TMDBServiceSettingsV3:AuthToken"] = configuredToken })
                .Build();
            StubHttpMessageHandler stub = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
            TMDBAuthorizationHandler handler = new(new TMDBMetadataServiceContext { AuthToken = contextToken }, configuration) { InnerHandler = stub };
            using HttpMessageInvoker invoker = new(handler);
            using HttpRequestMessage request = new(HttpMethod.Get, "https://fake.tmdb.test/3/movie/1");
            if (existingToken != null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", existingToken);
            }

            await invoker.SendAsync(request, default);
            return stub.Requests[0];
        }

        [Fact]
        public async Task SendsTheConfiguredToken()
        {
            HttpRequestMessage sent = await SendAsync("abc");

            Assert.Equal("Bearer", sent.Headers.Authorization?.Scheme);
            Assert.Equal("abc", sent.Headers.Authorization?.Parameter);
        }

        [Fact]
        public async Task PrefersTheContextToken()
        {
            Assert.Equal("ctx", (await SendAsync("abc", contextToken: "ctx")).Headers.Authorization?.Parameter);
        }

        [Fact]
        public async Task SendsNothingWhenNoTokenIsConfigured()
        {
            Assert.Null((await SendAsync(null)).Headers.Authorization);
        }

        [Fact]
        public async Task KeepsAnExplicitTokenSetByTheRetryPolicy()
        {
            Assert.Equal("fresh", (await SendAsync("abc", existingToken: "fresh")).Headers.Authorization?.Parameter);
        }
    }
}
