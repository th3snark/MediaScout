using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TMDB.v3;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests
{
    public class SpecVersionCheckTests
    {
        private static HttpResponseMessage JsonResponse(string json) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(json, Encoding.UTF8, "application/json"),
           };

        private static (TMDBMetadataService Service, StubHttpMessageHandler DocsHandler) CreateServiceForSpecCheck(
           Func<HttpRequestMessage, HttpResponseMessage> docsResponder,
           bool cacheEnabled = false,
           string? cacheDirectory = null)
        {
            StubHttpMessageHandler? docsHandler = null;

            var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("API client should not be called by a spec-version check."));
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb.test/") };
            var resolvedCacheDirectory = cacheDirectory ?? Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var options = Options.Create(new TMDBMetadataServiceOptions
            {
                CacheEnabled = cacheEnabled,
                CacheDirectory = resolvedCacheDirectory,
                SpecVersionCacheDirectory = resolvedCacheDirectory,
            });

            docsHandler = new StubHttpMessageHandler(docsResponder);
            var docsClient = new HttpClient(docsHandler);
            var httpClientFactory = new StubHttpClientFactory(name => name switch
            {
                "TMDBDocsClient" => docsClient,
                _ => throw new InvalidOperationException($"Unexpected HttpClient name: {name}"),
            });

            var service = new TMDBMetadataService(client, options, new TMDBMetadataServiceContext(), NullLogger<TMDBMetadataService>.Instance, httpClientFactory);
            return (service, docsHandler);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_Success_ParsesVersionFromOpenApiJson()
        {
            var (service, docsHandler) = CreateServiceForSpecCheck(_ => JsonResponse("""{"openapi":"3.0.3","info":{"title":"TMDB API","version":"0.32.0"}}"""));

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.True(result.Success);
            Assert.Equal("0.32.0", result.Version);
            Assert.Single(docsHandler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_MalformedResponse_ReturnsFailureWithoutThrowing()
        {
            var (service, _) = CreateServiceForSpecCheck(_ => JsonResponse("not json"));

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.False(result.Success);
            Assert.NotNull(result.ErrorMessage);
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
            var cached = ApiSpecVersionInfo.Succeeded("0.30.0", DateTimeOffset.UtcNow);
            File.WriteAllText(Path.Combine(cacheDirectory, "tmdb-api-spec-version.json"), JsonSerializer.Serialize(cached));

            var (service, docsHandler) = CreateServiceForSpecCheck(
               _ => throw new InvalidOperationException("Docs client should not be called on a cache hit."),
               cacheEnabled: true,
               cacheDirectory: cacheDirectory);

            var result = await service.GetLatestApiSpecVersionAsync();

            Assert.True(result.Success);
            Assert.Equal("0.30.0", result.Version);
            Assert.Empty(docsHandler.Requests);
        }

        [Fact]
        public async System.Threading.Tasks.Task GetLatestApiSpecVersionAsync_ForceRefresh_BypassesCache()
        {
            var cacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(cacheDirectory);
            var cached = ApiSpecVersionInfo.Succeeded("0.30.0", DateTimeOffset.UtcNow);
            File.WriteAllText(Path.Combine(cacheDirectory, "tmdb-api-spec-version.json"), JsonSerializer.Serialize(cached));

            var (service, docsHandler) = CreateServiceForSpecCheck(
               _ => JsonResponse("""{"info":{"version":"0.32.0"}}"""),
               cacheEnabled: true,
               cacheDirectory: cacheDirectory);

            var result = await service.GetLatestApiSpecVersionAsync(forceRefresh: true);

            Assert.True(result.Success);
            Assert.Equal("0.32.0", result.Version);
            Assert.Single(docsHandler.Requests);
        }
    }
}
