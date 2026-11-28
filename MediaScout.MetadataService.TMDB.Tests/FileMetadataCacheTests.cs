using MediaScout.MetadataService.Common.Caching;
using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests
{
    public class FileMetadataCacheTests
    {
        private static string CreateTempDirectory() =>
           Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());

        [Fact]
        public async Task GetIfFreshAsync_ReturnsNull_WhenFileMissing()
        {
            var cache = new FileMetadataCache(CreateTempDirectory());

            var result = await cache.GetIfFreshAsync("missing.json", TimeSpan.FromDays(14), TestContext.Current.CancellationToken);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetIfFreshAsync_ReturnsNull_WhenExpired()
        {
            var directory = CreateTempDirectory();
            var cache = new FileMetadataCache(directory);
            await cache.SaveAsync("stale.json", "{}", TestContext.Current.CancellationToken);
            File.SetLastWriteTimeUtc(Path.Combine(directory, "stale.json"), DateTime.UtcNow - TimeSpan.FromDays(15));

            var result = await cache.GetIfFreshAsync("stale.json", TimeSpan.FromDays(14), TestContext.Current.CancellationToken);

            Assert.Null(result);
        }

        [Fact]
        public async Task GetIfFreshAsync_ReturnsContent_WhenFresh()
        {
            var directory = CreateTempDirectory();
            var cache = new FileMetadataCache(directory);
            await cache.SaveAsync("fresh.json", "{\"hello\":\"world\"}", TestContext.Current.CancellationToken);

            var result = await cache.GetIfFreshAsync("fresh.json", TimeSpan.FromDays(14), TestContext.Current.CancellationToken);

            Assert.Equal("{\"hello\":\"world\"}", result);
        }

        [Fact]
        public async Task SaveAsync_OverwritesExistingFile()
        {
            var directory = CreateTempDirectory();
            var cache = new FileMetadataCache(directory);
            await cache.SaveAsync("entry.json", "first", TestContext.Current.CancellationToken);

            await cache.SaveAsync("entry.json", "second", TestContext.Current.CancellationToken);

            Assert.Equal("second", await File.ReadAllTextAsync(Path.Combine(directory, "entry.json"), TestContext.Current.CancellationToken));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Constructor_Throws_WhenRootDirectoryMissing(string? rootDirectory)
        {
            Assert.Throws<ArgumentException>(() => new FileMetadataCache(rootDirectory!));
        }

        [Fact]
        public async Task GetIfFreshAsync_ReturnsNull_WhenMaxAgeIsZeroOrNegative()
        {
            var directory = CreateTempDirectory();
            var cache = new FileMetadataCache(directory);
            await cache.SaveAsync("entry.json", "{}", TestContext.Current.CancellationToken);

            Assert.Null(await cache.GetIfFreshAsync("entry.json", TimeSpan.Zero, TestContext.Current.CancellationToken));
            Assert.Null(await cache.GetIfFreshAsync("entry.json", TimeSpan.FromSeconds(-1), TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task GetIfFreshAsync_ReturnsNull_WhenFileIsLocked()
        {
            // A locked cache file must be treated as a miss (caller re-fetches live), not surface
            // the underlying IOException.
            var directory = CreateTempDirectory();
            var cache = new FileMetadataCache(directory);
            await cache.SaveAsync("locked.json", "{}", TestContext.Current.CancellationToken);
            string path = Path.Combine(directory, "locked.json");

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var result = await cache.GetIfFreshAsync("locked.json", TimeSpan.FromDays(14), TestContext.Current.CancellationToken);

                Assert.Null(result);
            }
        }

        [Fact]
        public async Task SaveAsync_SwallowsIOException_WhenFileIsLocked()
        {
            // A cache-write failure must never fail a call whose live fetch already succeeded.
            var directory = CreateTempDirectory();
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "locked.json");
            await File.WriteAllTextAsync(path, "original", TestContext.Current.CancellationToken);
            var cache = new FileMetadataCache(directory);

            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var exception = await Record.ExceptionAsync(() => cache.SaveAsync("locked.json", "updated", TestContext.Current.CancellationToken));

                Assert.Null(exception);
            }

            Assert.Equal("original", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        }
    }
}
