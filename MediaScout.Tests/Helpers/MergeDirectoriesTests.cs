using System;
using System.IO;
using System.Linq;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // Merging a folder into another, and fixing a folder's case, must never delete a video or stop to ask (a message box here
    // would hang a test, just as it hung a Process batch).
    public class MergeDirectoriesTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutMerge_" + Guid.NewGuid().ToString("N"));

        public MergeDirectoriesTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void MergingTwoFoldersHoldingTheSameFile_KeepsBoth_WhateverOverwriteSays(bool overwrite)
        {
            string source = Path.Combine(_root, "Show");
            string target = Path.Combine(_root, "Show (2011)");
            Directory.CreateDirectory(Path.Combine(source, "Season 1"));
            Directory.CreateDirectory(Path.Combine(target, "Season 1"));
            File.WriteAllText(Path.Combine(source, "Season 1", "ep.mkv"), "from the source");
            File.WriteAllText(Path.Combine(target, "Season 1", "ep.mkv"), "already there");

            bool sourceRemoved = FileSystemHelper.MergeDirectories(source, target, overwrite);

            string[] contents = [.. Directory.GetFiles(target, "*.mkv", SearchOption.AllDirectories).Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
            Assert.Equal(["already there", "from the source"], contents);
            Assert.Equal("already there", File.ReadAllText(Path.Combine(target, "Season 1", "ep.mkv"))); // the existing file keeps its name
            Assert.True(sourceRemoved);
            Assert.False(Directory.Exists(source));
        }

        [Fact]
        public void AFolderRenamedOnlyByCase_IsRenamedWithoutAsking()
        {
            string lower = Path.Combine(_root, "slow horses (2022)");
            Directory.CreateDirectory(lower);
            File.WriteAllText(Path.Combine(lower, "ep.mkv"), "episode");

            FileSystemHelper.MergeDirectories(lower, Path.Combine(_root, "Slow Horses (2022)"), false);

            Assert.Equal(["Slow Horses (2022)"], Directory.GetDirectories(_root).Select(Path.GetFileName));
            Assert.Equal("episode", File.ReadAllText(Path.Combine(_root, "Slow Horses (2022)", "ep.mkv")));
        }
    }
}
