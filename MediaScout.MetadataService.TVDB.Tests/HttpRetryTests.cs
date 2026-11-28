using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests
{
    // Covers the shared retry helpers in MediaScout.MetadataService.Common that all three service libraries use.
    public class HttpRetryTests
    {
        private sealed class ScriptedHandler : HttpMessageHandler
        {
            private readonly Queue<HttpStatusCode> _responses;

            public ScriptedHandler(params HttpStatusCode[] responses) => _responses = new Queue<HttpStatusCode>(responses);

            public List<string?> Authorizations { get; } = [];

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Authorizations.Add(request.Headers.Authorization?.Parameter);
                return Task.FromResult(new HttpResponseMessage(_responses.Dequeue()));
            }
        }

        private sealed class Category;

        private static HttpClient CreateClient(ScriptedHandler handler, Func<HttpRequestMessage, Task<bool>>? refresh)
        {
            ServiceCollection services = new();
            services.AddLogging();

            IHttpClientBuilder builder = services.AddHttpClient("test");
            if (refresh != null)
            {
                builder = builder.AddUnauthorizedRetry((_, request, _) => refresh(request));
            }

            builder.AddTransientRetry<Category>("Test").ConfigurePrimaryHttpMessageHandler(() => handler);

            return services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>().CreateClient("test");
        }

        [Fact]
        public async Task Unauthorized_RefreshesCredentials_AndResendsOnce()
        {
            ScriptedHandler handler = new(HttpStatusCode.Unauthorized, HttpStatusCode.OK);
            HttpClient client = CreateClient(handler, request =>
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fresh");
                return Task.FromResult(true);
            });

            using HttpResponseMessage response = await client.GetAsync("http://localhost/x", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal([null, "fresh"], handler.Authorizations);
        }

        [Fact]
        public async Task Unauthorized_WhenNothingToRefresh_ReturnsTheUnauthorizedResponse()
        {
            ScriptedHandler handler = new(HttpStatusCode.Unauthorized);
            HttpClient client = CreateClient(handler, _ => Task.FromResult(false));

            using HttpResponseMessage response = await client.GetAsync("http://localhost/x", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Single(handler.Authorizations);
        }

        [Fact]
        public async Task Unauthorized_IsRetriedOnlyOnce()
        {
            ScriptedHandler handler = new(HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized);
            HttpClient client = CreateClient(handler, _ => Task.FromResult(true));

            using HttpResponseMessage response = await client.GetAsync("http://localhost/x", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(2, handler.Authorizations.Count);
        }

        [Fact]
        public async Task TransientServerError_IsRetried()
        {
            ScriptedHandler handler = new(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
            HttpClient client = CreateClient(handler, refresh: null);

            using HttpResponseMessage response = await client.GetAsync("http://localhost/x", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(2, handler.Authorizations.Count);
        }

        [Fact]
        public async Task NotFound_IsNotRetried()
        {
            ScriptedHandler handler = new(HttpStatusCode.NotFound);
            HttpClient client = CreateClient(handler, refresh: null);

            using HttpResponseMessage response = await client.GetAsync("http://localhost/x", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Single(handler.Authorizations);
        }
    }
}
