using MediaScout.MetadataService.TMDB.v3;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests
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

        private static (TMDBMetadataService Service, HangingHandler Handler) CreateService()
        {
            var handler = new HangingHandler();
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb.test/") };
            string directory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());
            var options = Options.Create(new TMDBMetadataServiceOptions
            {
                AutoCompleteImagePaths = true,
                CacheEnabled = false,
                CacheDirectory = directory,
                SpecVersionCacheDirectory = directory,
            });
            var service = new TMDBMetadataService(client, options, new TMDBMetadataServiceContext(), NullLogger<TMDBMetadataService>.Instance, new StubHttpClientFactory(_ => throw new InvalidOperationException("Docs client should not be called in this test.")));
            return (service, handler);
        }

        private static async Task AssertCancelsInFlightAsync(Func<TMDBMetadataService, CancellationToken, Task> call)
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
        public Task SearchMovieAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchMovieAsync("Heat", cancellationToken: token));

        [Fact]
        public Task GetMovieByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetMovieByIdAsync(949, cancellationToken: token));

        [Fact]
        public Task FindByExternalIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.FindByExternalIdAsync("tt0133093", "imdb_id", cancellationToken: token));

        [Fact]
        public Task GetMovieCreditsAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetMovieCreditsAsync(949, cancellationToken: token));

        [Fact]
        public Task GetTVShowByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetTVShowByIdAsync(1396, cancellationToken: token));

        [Fact]
        public Task GetTvAggregateCreditsAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetTvAggregateCreditsAsync(1396, cancellationToken: token));

        [Fact]
        public Task SearchTVShowAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchTVShowAsync("The Bridge", cancellationToken: token));

        [Fact]
        public Task GetMovieImagesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetMovieImagesAsync(603, token));

        [Fact]
        public Task SearchPersonAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchPersonAsync("Keanu Reeves", cancellationToken: token));

        [Fact]
        public Task GetPersonByIdAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetPersonByIdAsync(6384, cancellationToken: token));

        [Fact]
        public Task GetPersonImagesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetPersonImagesAsync(6384, token));
    }
}
