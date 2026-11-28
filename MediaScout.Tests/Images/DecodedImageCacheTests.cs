using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class DecodedImageCacheTests
    {
        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 64)]
        [InlineData(64, 64)]
        [InlineData(65, 128)]
        [InlineData(200, 256)]
        [InlineData(1024, 1024)]
        [InlineData(2049, 2049)] // above the largest bucket: returned unchanged, not rounded
        public void RoundUpToBucket_SnapsToNearestFixedBucket(int requested, int expected)
        {
            Assert.Equal(expected, DecodedImageCache.RoundUpToBucket(requested));
        }

        [Fact]
        public void TryGet_MissForUnknownKey()
        {
            DecodedImageCache cache = new(maxBytes: 10 * 1024 * 1024);
            ImageCacheKey key = new(@"C:\poster.jpg", 256, 1);

            bool found = cache.TryGet(key, out BitmapImage? image);

            Assert.False(found);
            Assert.Null(image);
        }

        [Fact]
        public void SetThenTryGet_RoundTripsTheSameInstance()
        {
            DecodedImageCache cache = new(maxBytes: 10 * 1024 * 1024);
            ImageCacheKey key = new(@"C:\poster.jpg", 256, 1);
            BitmapImage image = CreateBitmap(64, 64);

            cache.Set(key, image);
            bool found = cache.TryGet(key, out BitmapImage? cached);

            Assert.True(found);
            Assert.Same(image, cached);
        }

        [Fact]
        public void DifferentLastWriteTicks_IsACacheMiss()
        {
            // This is the whole staleness story: overwriting a file on disk changes its
            // last-write-time, which changes the key, so a scan re-downloading a thumbnail is
            // picked up automatically with no explicit invalidation call anywhere.
            DecodedImageCache cache = new(maxBytes: 10 * 1024 * 1024);
            string path = @"C:\actor.jpg";
            cache.Set(new ImageCacheKey(path, 128, lastWriteTicks: 1), CreateBitmap(32, 32));

            bool found = cache.TryGet(new ImageCacheKey(path, 128, lastWriteTicks: 2), out BitmapImage? cached);

            Assert.False(found);
            Assert.Null(cached);
        }

        [Fact]
        public void KeyLookup_IsCaseInsensitiveOnPath()
        {
            DecodedImageCache cache = new(maxBytes: 10 * 1024 * 1024);
            BitmapImage image = CreateBitmap(32, 32);
            cache.Set(new ImageCacheKey(@"C:\Actors\Tom.jpg", 128, 1), image);

            bool found = cache.TryGet(new ImageCacheKey(@"c:\actors\tom.jpg", 128, 1), out BitmapImage? cached);

            Assert.True(found);
            Assert.Same(image, cached);
        }

        [Fact]
        public void Set_EvictsLeastRecentlyUsedOnceOverByteBudget()
        {
            // Each 64x64 Pbgra32 bitmap is ~16KB (64*64*4) by DecodedImageCache's own estimate.
            // A ~20KB budget fits one comfortably but not two, so adding a second must evict the
            // first rather than let memory grow unbounded across a large library.
            DecodedImageCache cache = new(maxBytes: 20 * 1024);
            ImageCacheKey firstKey = new(@"C:\first.jpg", 64, 1);
            ImageCacheKey secondKey = new(@"C:\second.jpg", 64, 1);

            cache.Set(firstKey, CreateBitmap(64, 64));
            cache.Set(secondKey, CreateBitmap(64, 64));

            Assert.False(cache.TryGet(firstKey, out _));
            Assert.True(cache.TryGet(secondKey, out _));
        }

        [Fact]
        public void TryGet_RefreshesRecencySoItSurvivesEviction()
        {
            // Budget fits two 64x64 (~16KB each) entries but not three, so adding a third forces
            // exactly one eviction - which one depends on which was least recently touched.
            DecodedImageCache cache = new(maxBytes: 40 * 1024);
            ImageCacheKey firstKey = new(@"C:\first.jpg", 64, 1);
            ImageCacheKey secondKey = new(@"C:\second.jpg", 64, 1);
            ImageCacheKey thirdKey = new(@"C:\third.jpg", 64, 1);

            cache.Set(firstKey, CreateBitmap(64, 64));
            cache.Set(secondKey, CreateBitmap(64, 64));
            cache.TryGet(firstKey, out _); // touch "first" so "second" becomes the LRU victim
            cache.Set(thirdKey, CreateBitmap(64, 64));

            Assert.True(cache.TryGet(firstKey, out _));
            Assert.False(cache.TryGet(secondKey, out _));
            Assert.True(cache.TryGet(thirdKey, out _));
        }

        [Fact]
        public void EvictPath_RemovesEveryDecodeWidthForThatPath()
        {
            DecodedImageCache cache = new(maxBytes: 10 * 1024 * 1024);
            string path = @"C:\poster.jpg";
            cache.Set(new ImageCacheKey(path, 128, 1), CreateBitmap(32, 32));
            cache.Set(new ImageCacheKey(path, 256, 1), CreateBitmap(64, 64));
            cache.Set(new ImageCacheKey(@"C:\other.jpg", 128, 1), CreateBitmap(32, 32));

            cache.EvictPath(path);

            Assert.False(cache.TryGet(new ImageCacheKey(path, 128, 1), out _));
            Assert.False(cache.TryGet(new ImageCacheKey(path, 256, 1), out _));
            Assert.True(cache.TryGet(new ImageCacheKey(@"C:\other.jpg", 128, 1), out _));
        }

        [Fact]
        public void EvictPath_AfterLruEviction_IsANoOpAndDoesNotThrow()
        {
            // Exercises the path index's bookkeeping on the LRU-eviction side (EvictIfOverBudget),
            // not just EvictPath's own removal side: once "first" is pushed out by the byte
            // budget, its path must no longer be tracked at all, so a later explicit EvictPath
            // call for that same path (e.g. a stale ImageFileChangedMessage arriving after the
            // decoded copy already aged out) is a harmless no-op rather than acting on a dangling
            // entry.
            DecodedImageCache cache = new(maxBytes: 20 * 1024);
            ImageCacheKey firstKey = new(@"C:\first.jpg", 64, 1);
            ImageCacheKey secondKey = new(@"C:\second.jpg", 64, 1);

            cache.Set(firstKey, CreateBitmap(64, 64));
            cache.Set(secondKey, CreateBitmap(64, 64)); // evicts "first" via the byte budget

            cache.EvictPath(@"C:\first.jpg");

            Assert.True(cache.TryGet(secondKey, out _));
        }

        // Builds a small, real, frozen BitmapImage of the requested pixel size without touching
        // disk or network - enough for DecodedImageCache's byte-estimate/eviction logic, which
        // only reads PixelWidth/PixelHeight, to behave exactly as it would for a decoded JPEG.
        private static BitmapImage CreateBitmap(int width, int height)
        {
            DrawingVisual visual = new();
            using (DrawingContext context = visual.RenderOpen())
            {
                context.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
            }

            RenderTargetBitmap renderTarget = new(width, height, 96, 96, PixelFormats.Pbgra32);
            renderTarget.Render(visual);

            PngBitmapEncoder encoder = new();
            encoder.Frames.Add(BitmapFrame.Create(renderTarget));

            using MemoryStream memoryStream = new();
            encoder.Save(memoryStream);

            return BitmapImageHelper.LoadFromBytes(memoryStream.ToArray())!;
        }
    }
}
