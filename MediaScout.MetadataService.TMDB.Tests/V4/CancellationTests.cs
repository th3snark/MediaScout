using MediaScout.MetadataService.TMDB.v4;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests.V4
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

        private static async Task AssertCancelsInFlightAsync(Func<TMDBMetadataServiceV4, CancellationToken, Task> call)
        {
            var handler = new HangingHandler();
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb-v4.test/") };
            var service = new TMDBMetadataServiceV4(client, Options.Create(new TMDBMetadataServiceV4Options()), new TMDBMetadataServiceV4Context(), NullLogger<TMDBMetadataServiceV4>.Instance);
            using var cts = new CancellationTokenSource();

            Task pending = call(service, cts.Token);
            await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.False(pending.IsCompleted);

            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public Task GetListDetailsAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetListDetailsAsync(8, cancellationToken: token));

        [Fact]
        public Task GetListItemStatusAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetListItemStatusAsync(8, "movie", 603, token));
    }
}
