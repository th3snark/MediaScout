using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class RemoteImageFetcherTests
    {
        private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            public int Requests { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                return Task.FromResult(respond(request));
            }
        }

        private static HttpResponseMessage Ok(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

        [Fact]
        public async Task ReturnsTheBytesOfAnHttpsImage()
        {
            byte[] bytes = [1, 2, 3, 4];
            Handler handler = new(_ => Ok(bytes));

            byte[] result = await RemoteImageFetcher.GetBytesAsync(new HttpClient(handler), "https://fake.test/a.jpg", TestContext.Current.CancellationToken);

            Assert.Equal(bytes, result);
        }

        [Theory]
        [InlineData("file:///C:/Windows/win.ini")]
        [InlineData(@"C:\Windows\win.ini")]
        [InlineData("ftp://fake.test/a.jpg")]
        [InlineData("/a.jpg")]
        public async Task RefusesAnythingButHttpOrHttpsWithoutSendingARequest(string url)
        {
            Handler handler = new(_ => Ok([1]));

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                RemoteImageFetcher.GetBytesAsync(new HttpClient(handler), url, TestContext.Current.CancellationToken));

            Assert.Equal(0, handler.Requests);
        }

        [Fact]
        public async Task RefusesABodyOverTheLimit()
        {
            Handler handler = new(_ => Ok(new byte[2000]));

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                RemoteImageFetcher.GetBytesAsync(new HttpClient(handler), "https://fake.test/a.jpg", TestContext.Current.CancellationToken, maxBytes: 1000));
        }

        [Fact]
        public async Task RefusesAStreamThatOutgrowsTheLimitWithNoContentLength()
        {
            Handler handler = new(_ =>
            {
                HttpResponseMessage response = new(HttpStatusCode.OK) { Content = new StreamContent(new System.IO.MemoryStream(new byte[5000])) };
                response.Content.Headers.ContentLength = null;
                return response;
            });

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                RemoteImageFetcher.GetBytesAsync(new HttpClient(handler), "https://fake.test/a.jpg", TestContext.Current.CancellationToken, maxBytes: 1000));
        }

        [Fact]
        public async Task AFailedStatusIsAnHttpRequestException()
        {
            Handler handler = new(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

            await Assert.ThrowsAsync<HttpRequestException>(() =>
                RemoteImageFetcher.GetBytesAsync(new HttpClient(handler), "https://fake.test/a.jpg", TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task DownloadHelperDoesNotWriteAFileForANonWebAddress()
        {
            string target = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".jpg");
            ImageDownloadHelper helper = new(new HttpClient(new Handler(_ => Ok([1]))), new CommunityToolkit.Mvvm.Messaging.WeakReferenceMessenger());

            Exception ex = await Assert.ThrowsAsync<Exception>(() => helper.DownloadToFileAsync("file:///C:/Windows/win.ini", target, TestContext.Current.CancellationToken));

            Assert.IsType<HttpRequestException>(ex.InnerException);
            Assert.False(System.IO.File.Exists(target));
        }
    }
}
