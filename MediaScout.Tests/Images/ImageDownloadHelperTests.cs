using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class ImageDownloadHelperTests
    {
        private sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                throw exception;
        }

        private static ImageDownloadHelper Create(Exception exception) =>
            new(new HttpClient(new ThrowingHandler(exception)), new WeakReferenceMessenger());

        [Fact]
        public async Task Cancellation_IsRethrownAsACancellation()
        {
            ImageDownloadHelper helper = Create(new TaskCanceledException("A task was canceled."));

            await Assert.ThrowsAsync<TaskCanceledException>(() =>
                helper.DownloadToFileAsync("https://fake.test/a.jpg", System.IO.Path.Combine(System.IO.Path.GetTempPath(), "never.jpg"), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task OtherFailures_AreStillWrappedWithTheirMessage()
        {
            ImageDownloadHelper helper = Create(new HttpRequestException("boom"));

            Exception ex = await Assert.ThrowsAsync<Exception>(() =>
                helper.DownloadToFileAsync("https://fake.test/a.jpg", System.IO.Path.Combine(System.IO.Path.GetTempPath(), "never.jpg"), TestContext.Current.CancellationToken));

            Assert.Equal("boom", ex.Message);
            Assert.IsType<HttpRequestException>(ex.InnerException);
        }
    }
}
