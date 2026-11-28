using System;
using System.Net.Http;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using Xunit;

namespace MediaScout.Tests
{
    // A minimal stand-in for the real DI-registered IHttpClientFactory - ImageLoader.Initialize
    // only uses it to build _httpClient, which these tests never exercise.
    internal sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    public class ImageLoaderNotifyTests
    {
        [Fact]
        public async Task NotifyFileChanged_InvokesLiveSubscriber()
        {
            string? received = null;
            EventHandler<ImageFileChangedEventArgs> handler = (sender, e) => received = e.FilePath;

            // The subscriber must be kept alive by the caller (mirrors ImageUserControl's
            // _fileChangedHandler field) - ImageLoader only holds this weakly.
            ImageLoader.AddWeakFileChangedHandler(handler);

            ImageLoader.NotifyFileChanged(@"C:\some\path\poster.jpg");

            Assert.Equal(@"C:\some\path\poster.jpg", received);

            // Keep the handler reachable until after the assertion so the JIT/GC can't collect it
            // early during the test itself.
            GC.KeepAlive(handler);
            await Task.CompletedTask;
        }

        [Fact]
        public void NotifyFileChanged_PrunesCollectedSubscribers()
        {
            // Regression guard for the leak this whole mechanism exists to avoid: once a subscriber
            // is no longer referenced anywhere else, a later NotifyFileChanged must neither invoke
            // it (impossible - it's gone) nor throw while pruning it from the list.
            AddCollectableSubscriber();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Exception? thrown = Record.Exception(() => ImageLoader.NotifyFileChanged(@"C:\other\path.jpg"));

            Assert.Null(thrown);
        }

        // Isolated so the local `handler` and its captured state have no other roots once this
        // method returns, letting the GC.Collect() above actually reclaim it.
        private static void AddCollectableSubscriber()
        {
            bool[] wasInvoked = new bool[1];
            EventHandler<ImageFileChangedEventArgs> handler = (sender, e) => wasInvoked[0] = true;
            ImageLoader.AddWeakFileChangedHandler(handler);
        }

        [Fact]
        public void Initialize_WiresImageFileChangedMessageToNotifyFileChanged()
        {
            // Exercises the exact registration ImageLoader.Initialize performs in production
            // (SingleInstanceManager calls it once at startup with the real DI messenger) - proves
            // a message published on the real WeakReferenceMessenger reaches NotifyFileChanged,
            // which in turn reaches this test's own weak subscriber.
            IMessenger messenger = new WeakReferenceMessenger();
            ImageLoader.Initialize(new FakeHttpClientFactory(), messenger);

            string? received = null;
            EventHandler<ImageFileChangedEventArgs> handler = (sender, e) => received = e.FilePath;
            ImageLoader.AddWeakFileChangedHandler(handler);

            messenger.Send(new ImageFileChangedMessage(@"C:\wired\path.jpg"));

            Assert.Equal(@"C:\wired\path.jpg", received);
            GC.KeepAlive(handler);
        }
    }
}
