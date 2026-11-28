using System;
using System.IO;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // Moving a media file or folder must never lose a file, so the ways it can go are pinned here. Deleting a replaced file
    // goes to the Recycle Bin, which a test should not fill, so the "overwrite accepted" path is left to the Scout scenarios.
    public class FileMoveTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutMove_" + Guid.NewGuid().ToString("N"));

        public FileMoveTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            AppMessageBox.Handler = null;
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private string Write(string name, string content)
        {
            string path = Path.Combine(_root, name);
            File.WriteAllText(path, content);
            return path;
        }

        [Fact]
        public void AFileMovesToAFreeName()
        {
            string source = Write("a.mkv", "video");
            string target = Path.Combine(_root, "b.mkv");

            FileInfo moved = FileSystemHelper.MoveFile(new FileInfo(source), target, overwrite: false);

            Assert.Equal(target, moved.FullName);
            Assert.False(File.Exists(source));
            Assert.Equal("video", File.ReadAllText(target));
        }

        [Fact]
        public void TheStringOverloadSaysWhetherTheFileMoved()
        {
            string source = Write("a.mkv", "video");

            Assert.True(FileSystemHelper.MoveFile(source, Path.Combine(_root, "b.mkv"), overwrite: false));
            Assert.False(FileSystemHelper.MoveFile(Path.Combine(_root, "b.mkv"), Path.Combine(_root, "b.mkv"), overwrite: true));
        }

        [Fact]
        public void ARenameOnlyByCaseKeepsTheFile()
        {
            string source = Write("show - s01e01.mkv", "video");
            string target = Path.Combine(_root, "Show - S01E01.mkv");

            FileSystemHelper.MoveFile(new FileInfo(source), target, overwrite: true);

            Assert.Equal(["Show - S01E01.mkv"], System.Linq.Enumerable.Select(Directory.GetFiles(_root), Path.GetFileName));
            Assert.Equal("video", File.ReadAllText(target));
        }

        [Fact]
        public void ARenameOnlyByCaseNeverAsksToOverwrite_AndReturnsTheRenamedFile()
        {
            string source = Write("show - s01e01.mkv", "video");
            string target = Path.Combine(_root, "Show - S01E01.mkv");
            AppMessageBox.Handler = _ => throw new Xunit.Sdk.XunitException("A rename that only changes capitals must not ask.");

            FileInfo result = FileSystemHelper.MoveFile(new FileInfo(source), target, overwrite: false);

            Assert.Equal(target, result.FullName);
            Assert.Equal(["Show - S01E01.mkv"], System.Linq.Enumerable.Select(Directory.GetFiles(_root), Path.GetFileName));
        }

        [Fact]
        public void DecliningTheOverwriteLeavesBothFiles()
        {
            string source = Write("new.mkv", "incoming");
            string target = Write("old.mkv", "already there");
            AppMessageBox.Handler = _ => System.Windows.MessageBoxResult.No;

            FileInfo result = FileSystemHelper.MoveFile(new FileInfo(source), target, overwrite: false);

            Assert.Equal(source, result.FullName);
            Assert.Equal("incoming", File.ReadAllText(source));
            Assert.Equal("already there", File.ReadAllText(target));
        }

        [Fact]
        public void MergingIntoAFolderThatDoesNotExistMovesIt()
        {
            string source = Path.Combine(_root, "Show");
            Directory.CreateDirectory(source);
            File.WriteAllText(Path.Combine(source, "ep.mkv"), "video");
            string target = Path.Combine(_root, "Show (2011)");

            bool sourceRemoved = FileSystemHelper.MergeDirectories(source, target, overwrite: false);

            Assert.False(sourceRemoved);
            Assert.False(Directory.Exists(source));
            Assert.True(File.Exists(Path.Combine(target, "ep.mkv")));
        }

        [Fact]
        public void MergingIntoAnExistingFolderMovesTheFilesAcrossAndRemovesTheEmptiedSource()
        {
            string source = Path.Combine(_root, "Show");
            string target = Path.Combine(_root, "Show (2011)");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(source, "ep.mkv"), "video");

            bool sourceRemoved = FileSystemHelper.MergeDirectories(source, target, overwrite: false);

            Assert.True(sourceRemoved);
            Assert.False(Directory.Exists(source));
            Assert.True(File.Exists(Path.Combine(target, "ep.mkv")));
        }

        [Fact]
        public void AHiddenFolderIsCreatedHidden_AndStaysSoWhenAskedAgain()
        {
            string path = Path.Combine(_root, ".actors");

            FileSystemHelper.CreateHiddenFolder(path);
            FileSystemHelper.CreateHiddenFolder(path);

            Assert.True(new DirectoryInfo(path).Attributes.HasFlag(FileAttributes.Hidden));
        }

        [Fact]
        public void TheDirectoryNameIsTheLastPartOfThePath()
        {
            Assert.Equal("Show (2011)", FileSystemHelper.GetDirectoryName(Path.Combine(_root, "Show (2011)")));
        }

        [Fact]
        public void AFreeVideoNameIsUsedAsItIs()
        {
            (string name, string path) = FileSystemHelper.FindUnusedVideoName(_root, "Heat (1995)", ".mkv", Path.Combine(_root, "other.mkv"));

            Assert.Equal("Heat (1995)", name);
            Assert.Equal(Path.Combine(_root, "Heat (1995).mkv"), path);
        }

        [Fact]
        public void ATakenVideoNameGetsTheNextFreeNumber_AndNeverReplacesTheOtherFile()
        {
            Write("Heat (1995).mkv", "first");
            Write("Heat (1995) #2.mkv", "second");

            (string name, string path) = FileSystemHelper.FindUnusedVideoName(_root, "Heat (1995)", ".mkv", Path.Combine(_root, "incoming.mkv"));

            Assert.Equal("Heat (1995) #3", name);
            Assert.Equal(Path.Combine(_root, "Heat (1995) #3.mkv"), path);
            Assert.False(File.Exists(path));
        }

        [Fact]
        public void TheSameFileUnderDifferentCaseKeepsItsPath_WhichStillExists()
        {
            // A rename that only changes the capitalisation is not given a number. The path still exists (it is the same file on
            // Windows); the scouts use IsTakenByAnotherFile to tell that apart from a different file and go ahead with the rename.
            string current = Write("heat (1995).mkv", "video");

            (string name, string path) = FileSystemHelper.FindUnusedVideoName(_root, "Heat (1995)", ".mkv", current);

            Assert.Equal("Heat (1995)", name);
            Assert.True(File.Exists(path));
        }

        [Fact]
        public void AFileIsNotTakenByItselfUnderDifferentCapitals_ButIsByAnotherFile()
        {
            string current = Write("heat (1995).mkv", "video");
            string other = Write("other.mkv", "video");

            Assert.False(FileSystemHelper.IsTakenByAnotherFile(Path.Combine(_root, "Heat (1995).mkv"), current));
            Assert.True(FileSystemHelper.IsTakenByAnotherFile(other, current));
            Assert.False(FileSystemHelper.IsTakenByAnotherFile(Path.Combine(_root, "missing.mkv"), current));
        }

        [Fact]
        public void WhenEveryNumberIsTakenTheLastCandidateIsReturnedAndStillExists()
        {
            Write("Heat.mkv", "x");
            for (int number = 2; number <= 100; number++)
            {
                Write($"Heat #{number}.mkv", "x");
            }

            (_, string path) = FileSystemHelper.FindUnusedVideoName(_root, "Heat", ".mkv", Path.Combine(_root, "incoming.mkv"));

            Assert.True(File.Exists(path));
        }
    }
}
