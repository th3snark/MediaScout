using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // The rules for files that appear in the TV and Movie drop boxes.
    public class DropBoxTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutDropBox_" + Guid.NewGuid().ToString("N"));

        public DropBoxTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private FileInfo File_(string relativePath)
        {
            string path = Path.Combine(_root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x");
            return new FileInfo(path);
        }

        [Fact]
        public void AFileInASeasonFolder_BelongsToTheShowAbove_WithTheSeasonNumber()
        {
            FileInfo file = File_(Path.Combine("The Bridge", "Season 2", "ep.mkv"));

            var placement = DropBox.ResolveTVPlacement(file, "Season", "Specials", _root);

            Assert.Equal("The Bridge", placement.ShowName);
            Assert.Equal(Path.Combine(_root, "The Bridge"), placement.SeriesDirectory.FullName);
            Assert.Equal(2, placement.SeasonNumber);
        }

        [Fact]
        public void AFileInTheSpecialsFolder_IsSeasonZero()
        {
            FileInfo file = File_(Path.Combine("The Bridge", "Specials", "ep.mkv"));

            var placement = DropBox.ResolveTVPlacement(file, "Season", "Specials", _root);

            Assert.Equal(0, placement.SeasonNumber);
            Assert.Equal("The Bridge", placement.ShowName);
        }

        [Fact]
        public void AFileDirectlyInAShowFolder_HasNoSeason()
        {
            FileInfo file = File_(Path.Combine("The Bridge", "ep.mkv"));

            var placement = DropBox.ResolveTVPlacement(file, "Season", "Specials", _root);

            Assert.Equal(-1, placement.SeasonNumber);
            Assert.Equal("The Bridge", placement.ShowName);
        }

        [Fact]
        public void AFileDirectlyInTheDropBox_HasNoShowName()
        {
            FileInfo file = File_("ep.mkv");

            var placement = DropBox.ResolveTVPlacement(file, "Season", "Specials", _root);

            Assert.Null(placement.ShowName);
            Assert.Equal(-1, placement.SeasonNumber);
        }

        [Fact]
        public void ASeasonFolderDirectlyInTheDropBox_HasNoShowName()
        {
            FileInfo file = File_(Path.Combine("Season 3", "ep.mkv"));

            var placement = DropBox.ResolveTVPlacement(file, "Season", "Specials", _root);

            Assert.Equal(3, placement.SeasonNumber);
            Assert.Null(placement.ShowName);
        }

        [Fact]
        public void ClaimingAPath_ExcludesASecondEventForTheSameFile_UntilItIsReleased()
        {
            FileInfo file = File_("ep.mkv");
            DropBox dropBox = new();

            Assert.True(dropBox.TryClaim(file.FullName));
            Assert.False(dropBox.TryClaim(file.FullName));
            Assert.False(dropBox.TryClaim(file.FullName.ToUpperInvariant()), "paths are compared ignoring case");

            dropBox.Release(file.FullName, claimed: true);
            Assert.True(dropBox.TryClaim(file.FullName));
        }

        [Fact]
        public void APathThatHasGone_CannotBeClaimed()
        {
            DropBox dropBox = new();

            Assert.False(dropBox.TryClaim(Path.Combine(_root, "moved-away.mkv")));
        }

        [Fact]
        public void ReleasingAPathThatWasNeverClaimed_LeavesAnotherClaimAlone()
        {
            FileInfo file = File_("ep.mkv");
            DropBox dropBox = new();
            Assert.True(dropBox.TryClaim(file.FullName));

            dropBox.Release(file.FullName, claimed: false);

            Assert.False(dropBox.TryClaim(file.FullName));
        }

        [Fact]
        public void AFileOpenedByAnotherProcess_IsInUse_AndAFreeOneIsNot()
        {
            FileInfo file = File_("ep.mkv");
            Assert.False(DropBox.FileInUse(file.FullName));

            using FileStream holder = new(file.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Assert.True(DropBox.FileInUse(file.FullName));
        }
    }
}
