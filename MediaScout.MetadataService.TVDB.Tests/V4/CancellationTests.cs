using MediaScout.MetadataService.TVDB.v4;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests.V4
{
    // The calls MediaScout's Cancel waits on must abort an in-flight request when the caller's token
    // is cancelled, not just between calls.
    public class CancellationTests
    {
        // Never answers: it only returns (by throwing) when the request's token is cancelled.
        private sealed class HangingHandler : HttpMessageHandler
        {
            public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Started.TrySetResult();
                await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new InvalidOperationException("Unreachable: the delay only ends by cancellation.");
            }
        }

        private static (TVDBMetadataService Service, HangingHandler Handler) CreateService()
        {
            var handler = new HangingHandler();
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tvdb-v4.test/") };
            string directory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var options = Options.Create(new TVDBMetadataServiceOptions
            {
                ApiKey = "test-api-key",
                Pin = "1234",
                CacheEnabled = false,
                CacheDirectory = directory,
                SpecVersionCacheDirectory = directory,
            });
            var service = new TVDBMetadataService(client, options, new TVDBMetadataServiceContext(), NullLogger<TVDBMetadataService>.Instance, new StubHttpClientFactory(_ => throw new InvalidOperationException("Docs client should not be called in this test.")));
            return (service, handler);
        }

        private static async Task AssertCancelsInFlightAsync(Func<TVDBMetadataService, CancellationToken, Task> call)
        {
            var (service, handler) = CreateService();
            using var cts = new CancellationTokenSource();

            Task pending = call(service, cts.Token);
            await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.False(pending.IsCompleted);

            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public Task SearchAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchAsync("The Bridge", "series", token));

        [Fact]
        public Task SearchAsyncWithALimit_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchAsync("The Bridge", "series", 200, token));

        [Fact]
        public Task SearchAsyncWithALimitAndYear_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchAsync("The Bridge", "series", 200, "2011", token));

        [Fact]
        public Task GetSeriesExtendedByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeriesExtendedByIdAsync(121361, includeTranslations: true, cancellationToken: token));

        [Fact]
        public Task GetAllSeriesEpisodesByIdAndLanguageAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetAllSeriesEpisodesByIdAndLanguageAsync("121361", "default", "eng", cancellationToken: token));

        [Fact]
        public Task GetSeriesTranslationByIdAndLanguageAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeriesTranslationByIdAndLanguageAsync(121361, "eng", token));

        [Fact]
        public Task GetLanguagesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetLanguagesAsync(token));

        [Fact]
        public Task GetSeriesByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeriesByIdAsync(121361, token));

        [Fact]
        public Task GetSeasonExtendedByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeasonExtendedByIdAsync(1, cancellationToken: token));

        [Fact]
        public Task GetSeasonTranslationByIdAndLanguageAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeasonTranslationByIdAndLanguageAsync(1, "eng", token));

        [Fact]
        public Task GetPersonByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetPersonByIdAsync(1, token));

        [Fact]
        public Task GetSeriesEpisodesByIdAndLanguageAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetSeriesEpisodesByIdAndLanguageAsync("121361", "default", "eng", cancellationToken: token));

        [Fact]
        public Task GetUpdatesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetUpdatesAsync(0, cancellationToken: token));
    }
}
