using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class CustomSubtitleFolderIndexTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString());

        public CustomSubtitleFolderIndexTests()
        {
            Directory.CreateDirectory(_tempDirectory);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, recursive: true);
            }
        }

        [Fact]
        public void TryReserve_FreeName_SucceedsAndRecordsOwner()
        {
            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", @"C:\Movies\Movie\Movie.mkv", out bool ownedByAnotherVideo);

            Assert.True(reserved);
            Assert.False(ownedByAnotherVideo);
        }

        [Fact]
        public void TryReserve_SameOwnerReprocessed_SucceedsAgain()
        {
            const string owner = @"C:\Movies\Movie\Movie.mkv";
            CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", owner, out _);

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", owner, out bool ownedByAnotherVideo);

            Assert.True(reserved);
            Assert.False(ownedByAnotherVideo);
        }

        [Fact]
        public void TryReserve_NameOwnedByDifferentVideo_FailsWithoutOverwritingOwnership()
        {
            CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show A\S01E01.mkv", out _);

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show B\S01E01.mkv", out bool ownedByAnotherVideo);

            Assert.False(reserved);
            Assert.True(ownedByAnotherVideo);

            // The original owner must still hold the name - re-check with the original owner succeeds.
            bool stillOwned = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show A\S01E01.mkv", out bool ownedByAnotherVideoOnRecheck);
            Assert.True(stillOwned);
            Assert.False(ownedByAnotherVideoOnRecheck);
        }

        [Fact]
        public void TryReserve_PersistsAcrossIndexReloads()
        {
            CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", @"C:\Movies\Movie\Movie.mkv", out _);

            Assert.True(File.Exists(Path.Combine(_tempDirectory, "mediascout-subtitle-index.json")));

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", @"C:\Movies\Different\Different.mkv", out bool ownedByAnotherVideo);

            Assert.False(reserved);
            Assert.True(ownedByAnotherVideo);
        }

        [Fact]
        public void TryReserve_CorruptIndexFile_TreatsAsEmptyRatherThanThrowing()
        {
            File.WriteAllText(Path.Combine(_tempDirectory, "mediascout-subtitle-index.json"), "{ not valid json");

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", @"C:\Movies\Movie\Movie.mkv", out bool ownedByAnotherVideo);

            Assert.True(reserved);
            Assert.False(ownedByAnotherVideo);
        }

        [Fact]
        public void Release_OwnedByCaller_RemovesReservationSoAnotherVideoCanClaimIt()
        {
            const string owner = @"C:\Movies\Movie\Movie.mkv";
            CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", owner, out _);

            CustomSubtitleFolderIndex.Release(_tempDirectory, "Movie.en.srt", owner);

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "Movie.en.srt", @"C:\Movies\Different\Different.mkv", out bool ownedByAnotherVideo);
            Assert.True(reserved);
            Assert.False(ownedByAnotherVideo);
        }

        [Fact]
        public void Release_OwnedByDifferentVideo_LeavesReservationIntact()
        {
            // Regression guard: deleting one video's own sidecar must never release a DIFFERENT
            // video's reservation for the same file name, even if the caller passes the wrong owner.
            CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show A\S01E01.mkv", out _);

            CustomSubtitleFolderIndex.Release(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show B\S01E01.mkv");

            bool reserved = CustomSubtitleFolderIndex.TryReserve(_tempDirectory, "S01E01.en.srt", @"C:\TV\Show B\S01E01.mkv", out bool ownedByAnotherVideo);
            Assert.False(reserved);
            Assert.True(ownedByAnotherVideo);
        }

        [Fact]
        public void Release_NoExistingEntry_DoesNotThrowOrCreateIndexFile()
        {
            CustomSubtitleFolderIndex.Release(_tempDirectory, "Movie.en.srt", @"C:\Movies\Movie\Movie.mkv");

            Assert.False(File.Exists(Path.Combine(_tempDirectory, "mediascout-subtitle-index.json")));
        }
    }
}
