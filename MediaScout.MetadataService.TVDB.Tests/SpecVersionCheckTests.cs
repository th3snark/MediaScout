using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TVDB.v4;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests
{
    public class SpecVersionCheckTests
    {
        private static HttpResponseMessage TextResponse(string body) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(body, Encoding.UTF8, "text/plain"),
           };

        private static (TVDBMetadataService Service, StubHttpMessageHandler DocsHandler) CreateServiceForSpecCheck(
           Func<HttpRequestMessage, HttpResponseMessage> docsResponder,
           bool cacheEnabled = false,
           string? cacheDirectory = null)
        {
            var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("API client should not be called by a spec-version check."));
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

            var docsHandler = new StubHttpMessageHandler(docsResponder);
            var docsClient = new HttpClient(docsHandler);
            var httpClientFactory = new StubHttpClientFactory(name => name switch
            {
                "TVDBDocsClient" => docsClient,
                _ => throw new InvalidOperationException($"Unexpected HttpClient name: {name}"),
            });

            var service = new TVDBMetadataService(client, options, new TVDBMetadataServiceContext(), NullLogger<TVDBMetadataService>.Instance, httpClientFactory);
            return (service, docsHandler);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_Success_ParsesVersionFromSwaggerYaml()
        {
            var (service, docsHandler) = CreateServiceForSpecCheck(_ => TextResponse("openapi: 3.0.0\ninfo:\n  title: TVDB API V4\n  version: 4.7.10\n  description: ...\n"));

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.True(result.Success);
            Assert.Equal("4.7.10", result.Version);
            Assert.Single(docsHandler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_MalformedResponse_ReturnsFailureWithoutThrowing()
        {
            var (service, _) = CreateServiceForSpecCheck(_ => TextResponse("this is not a swagger document"));

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.False(result.Success);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_NetworkFailure_ReturnsFailureWithoutThrowing()
        {
            var (service, _) = CreateServiceForSpecCheck(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.False(result.Success);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_CacheHit_SkipsNetworkCall()
        {
            var cacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(cacheDirectory);
            var cached = ApiSpecVersionInfo.Succeeded("4.7.9", DateTimeOffset.UtcNow);
            File.WriteAllText(Path.Combine(cacheDirectory, "tvdb-api-spec-version.json"), JsonSerializer.Serialize(cached));

            var (service, docsHandler) = CreateServiceForSpecCheck(
               _ => throw new InvalidOperationException("Docs client should not be called on a cache hit."),
               cacheEnabled: true,
               cacheDirectory: cacheDirectory);

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.True(result.Success);
            Assert.Equal("4.7.9", result.Version);
            Assert.Empty(docsHandler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_ForceRefresh_BypassesCache()
        {
            var cacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(cacheDirectory);
            var cached = ApiSpecVersionInfo.Succeeded("4.7.9", DateTimeOffset.UtcNow);
            File.WriteAllText(Path.Combine(cacheDirectory, "tvdb-api-spec-version.json"), JsonSerializer.Serialize(cached));

            var (service, docsHandler) = CreateServiceForSpecCheck(
               _ => TextResponse("openapi: 3.0.0\ninfo:\n  title: TVDB API V4\n  version: 4.7.10\n"),
               cacheEnabled: true,
               cacheDirectory: cacheDirectory);

            var result = await service.GetLatestApiSpecVersionAsync(forceRefresh: true);

            Assert.True(result.Success);
            Assert.Equal("4.7.10", result.Version);
            Assert.Single(docsHandler.Requests);
        }
    }
}
