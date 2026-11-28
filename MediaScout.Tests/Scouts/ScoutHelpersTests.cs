using System;
using System.Collections.Generic;
using System.IO;
using MediaScout.Models.NFO;
using MediaScout.Scouts;
using Xunit;

namespace MediaScout.Tests
{
    // The two helpers the TV and movie scouts share: moving a file, and writing a metadata file only when it needs writing.
    public class ScoutHelpersTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutScoutHelpers_" + Guid.NewGuid().ToString("N"));
        private readonly List<(string Text, MediaScoutMessage.MessageType Type)> _log = [];

        public ScoutHelpersTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private void Log(string text, MediaScoutMessage.MessageType type) => _log.Add((text, type));

        private string Write(string name, string content = "x")
        {
            string path = Path.Combine(_root, name);
            File.WriteAllText(path, content);
            return path;
        }

        [Fact]
        public void MovingAFileSaysWhatItDoes_AndReportsTheNewFolder()
        {
            string source = Write("a.mkv");
            string destination = Path.Combine(_root, "b.mkv");

            FileInfo moved = ScoutFileMover.Move(source, destination, isRenameOperation: false, overwrite: false, Log);

            Assert.Equal(destination, moved.FullName);
            Assert.True(File.Exists(destination));
            Assert.False(File.Exists(source));
            Assert.Equal([($"Moving {source} to ", MediaScoutMessage.MessageType.Task), (_root, MediaScoutMessage.MessageType.TaskResult)], _log);
        }

        [Fact]
        public void RenamingAFileReportsItsNewName()
        {
            string source = Write("a.mkv");

            ScoutFileMover.Move(source, Path.Combine(_root, "b.mkv"), isRenameOperation: true, overwrite: false, Log);

            Assert.Equal([("Renaming \"a.mkv\" to ", MediaScoutMessage.MessageType.Task), ("b.mkv", MediaScoutMessage.MessageType.TaskResult)], _log);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ADifferentFileAtTheDestinationIsNeverReplaced_WhateverOverwriteSays(bool overwrite)
        {
            string source = Write("incoming.mkv", "incoming");
            string existing = Write("taken.mkv", "already there");

            FileInfo moved = ScoutFileMover.Move(source, existing, isRenameOperation: false, overwrite, Log);

            Assert.Equal("already there", File.ReadAllText(existing));
            Assert.NotEqual(existing, moved.FullName);
            Assert.Equal("incoming", File.ReadAllText(moved.FullName));
        }

        [Fact]
        public void AMoveThatFailsIsReportedAndLeavesTheFileWhereItWas()
        {
            string missing = Path.Combine(_root, "not there.mkv");

            FileInfo result = ScoutFileMover.Move(missing, Path.Combine(_root, "b.mkv"), isRenameOperation: false, overwrite: false, Log);

            Assert.Equal(missing, result.FullName);
            Assert.Contains(_log, entry => entry.Type == MediaScoutMessage.MessageType.TaskError);
            Assert.DoesNotContain(_log, entry => entry.Text == "Canceled");
        }

        [Fact]
        public void AMissingMetadataFileIsWritten()
        {
            string path = Path.Combine(_root, "movie.nfo");
            int saves = 0;

            bool matchChanged = ScoutMetadataWriter.SaveIfNeeded<MovieNFO>(path, path, "1", nfo => nfo.ID, forceUpdate: false, technicalDetailsChanged: false, () => saves++, Log);

            Assert.False(matchChanged);
            Assert.Equal(1, saves);
            Assert.Equal([("Saving Metadata as " + path, MediaScoutMessage.MessageType.Task), ("Done", MediaScoutMessage.MessageType.TaskResult)], _log);
        }

        [Fact]
        public void AnUpToDateMetadataFileIsLeftAlone()
        {
            string path = Write("movie.nfo", "<movie><id>1</id></movie>");
            int saves = 0;

            ScoutMetadataWriter.SaveIfNeeded<MovieNFO>(path, path, "1", nfo => nfo.ID, forceUpdate: false, technicalDetailsChanged: false, () => saves++, Log);

            Assert.Equal(0, saves);
            Assert.Equal(("Already Exists, skipping", MediaScoutMessage.MessageType.TaskResult), _log[^1]);
        }

        [Theory]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void AnUpdateOrChangedTechnicalDetailsRewritesTheFile(bool forceUpdate, bool technicalDetailsChanged)
        {
            string path = Write("movie.nfo", "<movie><id>1</id></movie>");
            int saves = 0;

            ScoutMetadataWriter.SaveIfNeeded<MovieNFO>(path, path, "1", nfo => nfo.ID, forceUpdate, technicalDetailsChanged, () => saves++, Log);

            Assert.Equal(1, saves);
        }

        [Fact]
        public void AFileFromADifferentMatchIsRewritten_AndTheCallerIsToldTheMatchChanged()
        {
            string path = Write("movie.nfo", "<movie><id>1</id></movie>");
            int saves = 0;

            bool matchChanged = ScoutMetadataWriter.SaveIfNeeded<MovieNFO>(path, path, "2", nfo => nfo.ID, forceUpdate: false, technicalDetailsChanged: false, () => saves++, Log);

            Assert.True(matchChanged);
            Assert.Equal(1, saves);
        }
    }
}
