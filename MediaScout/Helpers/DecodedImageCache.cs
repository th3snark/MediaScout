using System;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace MediaScout.Helpers
{
    // Identifies one decoded bitmap: the source path/URL, the width it was decoded at, and (for
    // local files only) the source file's last-write-time in ticks. That last component is what
    // makes staleness structurally impossible - when a scan overwrites an actor thumb or a poster,
    // the next resolve computes a different key, misses the cache, and decodes the new bytes. No
    // caller anywhere in the app has to remember to invalidate anything for that to work.
    //
    // Remote URLs use LastWriteTicks = 0 and rely on TMDB/TVDB image URLs being effectively
    // content-addressed; the LRU eviction below is what bounds those instead.
    public readonly struct ImageCacheKey : IEquatable<ImageCacheKey>
    {
        public ImageCacheKey(string pathOrUrl, int decodeWidth, long lastWriteTicks)
        {
            PathOrUrl = pathOrUrl;
            DecodeWidth = decodeWidth;
            LastWriteTicks = lastWriteTicks;
        }

        public string PathOrUrl { get; }
        public int DecodeWidth { get; }
        public long LastWriteTicks { get; }

        public bool Equals(ImageCacheKey other) =>
            DecodeWidth == other.DecodeWidth
            && LastWriteTicks == other.LastWriteTicks
            && string.Equals(PathOrUrl, other.PathOrUrl, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object? obj) => obj is ImageCacheKey other && Equals(other);

        public override int GetHashCode() =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(PathOrUrl ?? string.Empty), DecodeWidth, LastWriteTicks);
    }

    /// <summary>
    /// A small in-memory LRU cache of already-decoded, frozen <see cref="BitmapImage"/> instances,
    /// keyed by <see cref="ImageCacheKey"/>. Bounded by estimated decoded byte size rather than
    /// entry count, because a 128px actor thumb and a full-resolution backdrop differ by roughly
    /// 350x - an entry-count cap could mean anywhere from a few MB to well over a GB resident.
    ///
    /// This caches decoded pixel surfaces the UI is actively displaying; it is unrelated to (and
    /// additive with) ImageDownloadHelper/FileMetadataCache, which never cache image bytes.
    /// </summary>
    public sealed class DecodedImageCache
    {
        private static readonly int[] WidthBuckets = { 64, 128, 256, 512, 1024, 2048 };

        private readonly Lock _lock = new();
        private readonly long _maxBytes;
        private readonly Dictionary<ImageCacheKey, LinkedListNode<Entry>> _entries = [];
        private readonly LinkedList<Entry> _lruOrder = new();

        // Secondary index for EvictPath: without this, evicting one path (the common case - a
        // scan overwriting a single poster) would require scanning every entry ever cached this
        // session (bounded by 96MB, not by count) just to find the handful sharing that path
        // across decode-width buckets. Kept in lockstep with _entries in Set/EvictIfOverBudget.
        private readonly Dictionary<string, HashSet<ImageCacheKey>> _keysByPath = [with(StringComparer.OrdinalIgnoreCase)];
        private long _currentBytes;

        public DecodedImageCache(long maxBytes)
        {
            _maxBytes = maxBytes;
        }

        // Rounds an arbitrary requested decode width up to a small set of fixed buckets, so that
        // callers passing slightly different literals (or a future caller deriving from layout)
        // don't each mint their own cache entry for what is visually the same thumbnail size.
        public static int RoundUpToBucket(int decodeWidth)
        {
            if (decodeWidth <= 0)
            {
                return 0;
            }

            foreach (int bucket in WidthBuckets)
            {
                if (decodeWidth <= bucket)
                {
                    return bucket;
                }
            }

            return decodeWidth;
        }

        public bool TryGet(ImageCacheKey key, out BitmapImage? image)
        {
            lock (_lock)
            {
                if (_entries.TryGetValue(key, out LinkedListNode<Entry>? node))
                {
                    _lruOrder.Remove(node);
                    _lruOrder.AddFirst(node);
                    image = node.Value.Image;
                    return true;
                }
            }

            image = null;
            return false;
        }

        public void Set(ImageCacheKey key, BitmapImage image)
        {
            if (image == null)
            {
                return;
            }

            long estimatedBytes = EstimateBytes(image);

            lock (_lock)
            {
                if (_entries.TryGetValue(key, out LinkedListNode<Entry>? existing))
                {
                    _currentBytes -= existing.Value.EstimatedBytes;
                    _lruOrder.Remove(existing);
                    _entries.Remove(key);
                }

                LinkedListNode<Entry> node = new(new Entry(key, image, estimatedBytes));
                _lruOrder.AddFirst(node);
                _entries[key] = node;
                _currentBytes += estimatedBytes;

                if (!_keysByPath.TryGetValue(key.PathOrUrl, out HashSet<ImageCacheKey>? keysForPath))
                {
                    keysForPath = [];
                    _keysByPath[key.PathOrUrl] = keysForPath;
                }
                keysForPath.Add(key);

                EvictIfOverBudget();
            }
        }

        // Sweeps every decode width cached for a given path/URL, e.g. after a scan overwrites a
        // poster file - called from ImageLoader.NotifyFileChanged, itself driven by
        // ImageFileChangedMessage. Not strictly required for correctness (LastWriteTicks already
        // makes the old entries unreachable) but keeps the cache from holding dead weight.
        //
        // Looks up _keysByPath instead of scanning _entries: this runs on every single image file
        // save (posters, backdrops, banners, actor thumbs), so a full-cache scan here would make
        // every save cost scale with the total number of distinct images ever decoded this
        // session (up to the 96MB budget), not with anything about the file just saved.
        public void EvictPath(string pathOrUrl)
        {
            lock (_lock)
            {
                if (!_keysByPath.TryGetValue(pathOrUrl, out HashSet<ImageCacheKey>? keysForPath))
                {
                    return;
                }

                foreach (ImageCacheKey key in keysForPath)
                {
                    if (_entries.TryGetValue(key, out LinkedListNode<Entry>? node))
                    {
                        _currentBytes -= node.Value.EstimatedBytes;
                        _lruOrder.Remove(node);
                        _entries.Remove(key);
                    }
                }

                _keysByPath.Remove(pathOrUrl);
            }
        }

        private void EvictIfOverBudget()
        {
            while (_currentBytes > _maxBytes && _lruOrder.Last != null)
            {
                LinkedListNode<Entry> lru = _lruOrder.Last;
                _currentBytes -= lru.Value.EstimatedBytes;
                _lruOrder.RemoveLast();
                _entries.Remove(lru.Value.Key);

                if (_keysByPath.TryGetValue(lru.Value.Key.PathOrUrl, out HashSet<ImageCacheKey>? keysForPath))
                {
                    keysForPath.Remove(lru.Value.Key);
                    if (keysForPath.Count == 0)
                    {
                        _keysByPath.Remove(lru.Value.Key.PathOrUrl);
                    }
                }
            }
        }

        private static long EstimateBytes(BitmapImage image) =>
            (long)image.PixelWidth * image.PixelHeight * 4;

        private readonly struct Entry
        {
            public Entry(ImageCacheKey key, BitmapImage image, long estimatedBytes)
            {
                Key = key;
                Image = image;
                EstimatedBytes = estimatedBytes;
            }

            public ImageCacheKey Key { get; }
            public BitmapImage Image { get; }
            public long EstimatedBytes { get; }
        }
    }
}
