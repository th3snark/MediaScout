using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;

namespace MediaScout.Helpers
{
    public sealed class ImageFileChangedEventArgs : EventArgs
    {
        public ImageFileChangedEventArgs(string filePath)
        {
            FilePath = filePath;
        }

        public string FilePath { get; }
    }

    /// <summary>
    /// Central async entry point for turning a local file path or a remote http(s) URL into a
    /// decoded, frozen <see cref="BitmapImage"/> without blocking the calling (typically UI)
    /// thread. This is the primitive <see cref="Controls.ImageUserControl"/>'s SourcePath DP is
    /// built on; nothing outside this file and BitmapImageHelper should call File.ReadAllBytes or
    /// construct a BitmapImage for display purposes.
    ///
    /// Owns two bounded gates (decoding is CPU-bound, fetching is network-bound - keeping them
    /// separate means a slow download never occupies a decode slot while the CPU sits idle) and a
    /// small decoded-image cache. Static/process-wide by design: the same actor thumbnail or
    /// season poster is very commonly requested by more than one control (a season tile and its
    /// detail pane; two ChangeImageDialog list boxes sharing a poster) and the whole point of the
    /// cache is for the second request to be free.
    /// </summary>
    public static class ImageLoader
    {
        // JPEG decode is CPU-bound. Beyond a handful in flight, concurrency only inflates peak
        // memory (each decode holds a full-resolution intermediate surface) without shortening
        // wall clock - and it starves the pool of the threads a concurrently running
        // MovieScout/TVScout needs for its HttpClient continuations. This is the ceiling that lets
        // a 50-tile non-virtualizing WrapPanel fill in visibly-staggered waves rather than as one
        // long stall.
        private static readonly SemaphoreSlim _decodeGate = new(Math.Clamp(Environment.ProcessorCount / 2, 2, 4));

        // Separate from the decode gate so a network round-trip never occupies a decode slot.
        // 6 matches the conventional per-host connection budget.
        private static readonly SemaphoreSlim _fetchGate = new(6);

        private static readonly DecodedImageCache _cache = new(96L * 1024 * 1024);

        private static HttpClient? _httpClient;

        // Used only when Initialize was never called (XAML designer, unit tests outside the DI container). Lazy so
        // concurrent first loads can't race to create two clients.
        private static readonly Lazy<HttpClient> _fallbackHttpClient = new(() => new HttpClient());

        // A static class has no natural "this" to hand IMessenger.Register as a recipient token;
        // this sentinel instance exists solely to serve as one.
        private sealed class MessengerRecipient { }
        private static readonly MessengerRecipient _messengerRecipient = new();

        // Deliberately NOT a plain .NET event: subscribing to a static event via += always creates
        // a strong reference from the event's invocation list to the delegate (and hence its
        // target), and with a live gallery of dozens of ImageUserControls that's a straightforward,
        // process-lifetime leak. Held as WeakReferences instead, pruned on every notify; the
        // subscriber (ImageUserControl) keeps its own handler delegate in a field so it isn't
        // collected out from under the weak reference while the control itself is still alive.
        private static readonly List<WeakReference<EventHandler<ImageFileChangedEventArgs>>> _fileChangedSubscribers = [];
        private static readonly Lock _subscribersLock = new();

        /// <summary>
        /// Call once at startup (see SingleInstanceManager) so remote fetches go through the app's
        /// configured HttpClient pipeline, and so a successful ImageDownloadHelper save reaches
        /// NotifyFileChanged. Falls back to a bare HttpClient if never called, so the XAML designer
        /// and unit tests that construct controls outside the DI container still work.
        /// </summary>
        public static void Initialize(IHttpClientFactory httpClientFactory, IMessenger messenger)
        {
            _httpClient = httpClientFactory.CreateClient(nameof(ImageLoader));
            messenger.Register<MessengerRecipient, ImageFileChangedMessage>(_messengerRecipient, (recipient, message) => NotifyFileChanged(message.FilePath));
        }

        /// <summary>
        /// Subscribes weakly to file-change notifications - see the field comment above. Callers
        /// (ImageUserControl) must keep the passed delegate alive in a field of their own for as
        /// long as they want to keep receiving notifications.
        /// </summary>
        public static void AddWeakFileChangedHandler(EventHandler<ImageFileChangedEventArgs> handler)
        {
            lock (_subscribersLock)
            {
                _fileChangedSubscribers.Add(new WeakReference<EventHandler<ImageFileChangedEventArgs>>(handler));
            }
        }

        public static void NotifyFileChanged(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return;
            }

            _cache.EvictPath(filePath);

            ImageFileChangedEventArgs args = new(filePath);
            List<EventHandler<ImageFileChangedEventArgs>> liveHandlers = [];

            lock (_subscribersLock)
            {
                _fileChangedSubscribers.RemoveAll(weakHandler => !weakHandler.TryGetTarget(out _));
                foreach (WeakReference<EventHandler<ImageFileChangedEventArgs>> weakHandler in _fileChangedSubscribers)
                {
                    if (weakHandler.TryGetTarget(out EventHandler<ImageFileChangedEventArgs>? handler))
                    {
                        liveHandlers.Add(handler);
                    }
                }
            }

            // Invoked outside the lock: a subscriber's handler may itself call back into
            // ImageLoader (e.g. to re-resolve), which would otherwise reenter _subscribersLock.
            foreach (EventHandler<ImageFileChangedEventArgs> handler in liveHandlers)
            {
                handler(null, args);
            }
        }

        public static bool IsRemote(string pathOrUrl) =>
            pathOrUrl != null
            && (pathOrUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                || pathOrUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

        public static Task<BitmapImage?> LoadAsync(string pathOrUrl, int decodeWidth, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(pathOrUrl))
            {
                return Task.FromResult<BitmapImage?>(null);
            }

            int bucketedWidth = DecodedImageCache.RoundUpToBucket(decodeWidth);
            return IsRemote(pathOrUrl)
                ? LoadRemoteAsync(pathOrUrl, bucketedWidth, cancellationToken)
                : LoadFileAsync(pathOrUrl, bucketedWidth, cancellationToken);
        }

        private static async Task<BitmapImage?> LoadFileAsync(string filePath, int decodeWidth, CancellationToken cancellationToken)
        {
            // One stat call, reused for both the existence check and the cache key's freshness
            // component - on a network share, issuing this twice per tile is measurable, and this
            // runs off the UI thread so it never blocks input either way.
            FileInfo fileInfo = await Task.Run(() => new FileInfo(filePath), cancellationToken).ConfigureAwait(false);
            if (!fileInfo.Exists)
            {
                return null;
            }

            ImageCacheKey key = new(filePath, decodeWidth, fileInfo.LastWriteTimeUtc.Ticks);
            if (_cache.TryGet(key, out BitmapImage? cached))
            {
                return cached;
            }

            await _decodeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Re-check after the wait: while queued, a sibling control bound to the SAME path
                // (a season tile and its detail pane; two cast members who happen to share a
                // photo) may already have decoded it.
                if (_cache.TryGet(key, out cached))
                {
                    return cached;
                }

                BitmapImage? image = await Task.Run(() => BitmapImageHelper.LoadFromFile(filePath, decodeWidth), cancellationToken).ConfigureAwait(false);
                if (image != null)
                {
                    _cache.Set(key, image);
                }

                return image;
            }
            finally
            {
                _decodeGate.Release();
            }
        }

        private static async Task<BitmapImage?> LoadRemoteAsync(string url, int decodeWidth, CancellationToken cancellationToken)
        {
            ImageCacheKey key = new(url, decodeWidth, 0);
            if (_cache.TryGet(key, out BitmapImage? cached))
            {
                return cached;
            }

            byte[] imageBytes;
            await _fetchGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                HttpClient client = _httpClient ?? _fallbackHttpClient.Value;
                imageBytes = await RemoteImageFetcher.GetBytesAsync(client, url, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
                // A dead/expired artwork URL becomes a placeholder, not a crash - this is the exact
                // failure mode the picker dialogs previously swallowed via WPF's implicit
                // ImageSourceConverter, with no diagnosis and no fallback.
                return null;
            }
            finally
            {
                _fetchGate.Release();
            }

            await _decodeGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                BitmapImage? image = await Task.Run(() => BitmapImageHelper.LoadFromBytes(imageBytes, decodeWidth), cancellationToken).ConfigureAwait(false);
                if (image != null)
                {
                    _cache.Set(key, image);
                }

                return image;
            }
            finally
            {
                _decodeGate.Release();
            }
        }
    }
}
