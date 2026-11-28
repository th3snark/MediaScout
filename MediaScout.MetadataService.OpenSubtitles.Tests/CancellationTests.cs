using MediaScout.MetadataService.OpenSubtitles.Model;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.OpenSubtitles.Tests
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

        private static (OpenSubtitlesMetadataService Service, HangingHandler Handler) CreateService()
        {
            var handler = new HangingHandler();
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.opensubtitles.test/api/v1/") };
            var options = Options.Create(new OpenSubtitlesMetadataServiceOptions
            {
                ApiKey = "test-api-key",
                UserAgent = "MediaScoutTests v1",
                CacheEnabled = false,
                CacheDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString()),
            });
            return (new OpenSubtitlesMetadataService(client, options, new OpenSubtitlesMetadataServiceContext()), handler);
        }

        private static async Task AssertCancelsInFlightAsync(Func<OpenSubtitlesMetadataService, CancellationToken, Task> call)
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
        public Task SearchSubtitlesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchSubtitlesAsync(new SubtitleSearchQuery { ImdbId = "0133093" }, token));

        [Fact]
        public Task DownloadSubtitleAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.DownloadSubtitleAsync(3311398, token));

        [Fact]
        public Task DownloadSubtitleContentAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.DownloadSubtitleContentAsync("https://dl.opensubtitles.com/download/abc123", token));

        [Fact]
        public Task GetUserInfoAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetUserInfoAsync(token));

        [Fact]
        public Task GetLanguagesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.GetLanguagesAsync(token));

        [Fact]
        public Task SearchFeaturesAsync_AbortsTheRequestInFlight() =>
            AssertCancelsInFlightAsync((service, token) => service.SearchFeaturesAsync("The Matrix", cancellationToken: token));
    }
}
