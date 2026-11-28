using System;
using System.IO;
using MediaScout.Services;
using Xunit;

namespace MediaScout.Tests
{
    public class SessionActivityStoreTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutSessionBadges-" + Guid.NewGuid().ToString("N"));

        public SessionActivityStoreTests() => Directory.CreateDirectory(_root);

        public void Dispose() => Directory.Delete(_root, true);

        private string Folder(string name)
        {
            string path = Path.Combine(_root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        [Fact]
        public void Record_DoesNothing_WhileTheFeatureIsOff()
        {
            SessionActivityStore store = new();

            store.Record(Folder("Show"), SessionActivity.Processed);

            Assert.Equal(0, store.Count);
        }

        [Fact]
        public void Record_KeepsEachKindWithItsOwnTime_AndTreatsTrailingSlashAndCaseAsTheSameFolder()
        {
            SessionActivityStore store = new() { Enabled = true };
            string folder = Folder("Show");
            DateTime first = new(2026, 11, 18, 9, 0, 0);
            DateTime second = first.AddHours(1);

            store.Record(folder, SessionActivity.Processed, first);
            store.Record(folder.ToUpperInvariant() + Path.DirectorySeparatorChar, SessionActivity.Stripped, second);

            var done = store.Get(folder);
            Assert.Equal(2, done.Count);
            Assert.Equal(first, done[SessionActivity.Processed]);
            Assert.Equal(second, done[SessionActivity.Stripped]);
            Assert.Equal(1, store.Count);
        }

        [Fact]
        public void Move_CarriesTheRecordToTheNewPath_AndMergesWithWhatIsThere()
        {
            SessionActivityStore store = new() { Enabled = true };
            string oldPath = Folder("Old");
            string newPath = Folder("New");
            DateTime early = new(2026, 11, 18, 9, 0, 0);
            DateTime late = early.AddHours(2);

            store.Record(oldPath, SessionActivity.Fetched, late);
            store.Record(newPath, SessionActivity.Fetched, early);
            store.Record(oldPath, SessionActivity.Artwork, early);
            store.Move(oldPath, newPath);

            Assert.Empty(store.Get(oldPath));
            var merged = store.Get(newPath);
            Assert.Equal(late, merged[SessionActivity.Fetched]);
            Assert.Equal(early, merged[SessionActivity.Artwork]);
        }

        [Fact]
        public void Changed_NamesTheFolder_AndClearEmptiesTheRecord()
        {
            SessionActivityStore store = new() { Enabled = true };
            string folder = Folder("Show");
            string? seen = "unset";
            store.Changed += path => seen = path;

            store.Record(folder, SessionActivity.Processed);
            Assert.Equal(SessionActivityStore.Normalise(folder), seen);

            store.Clear();
            Assert.Null(seen);
            Assert.Equal(0, store.Count);
        }

        [Fact]
        public void SaveAndLoad_RoundTrip_AndDropFoldersThatNoLongerExist()
        {
            string kept = Folder("Kept");
            string gone = Folder("Gone");
            string file = Path.Combine(_root, "state", "session.json");
            DateTime when = new(2026, 11, 18, 14, 32, 0);

            SessionActivityStore saved = new() { Enabled = true };
            saved.Record(kept, SessionActivity.Processed, when);
            saved.Record(gone, SessionActivity.Stripped, when);
            saved.Save(file);
            Directory.Delete(gone);

            SessionActivityStore loaded = new() { Enabled = true };
            loaded.Load(file);

            Assert.Equal(1, loaded.Count);
            Assert.Equal(when, loaded.Get(kept)[SessionActivity.Processed]);
        }

        [Fact]
        public void Load_ToleratesAMissingOrCorruptFile()
        {
            SessionActivityStore store = new() { Enabled = true };
            store.Record(Folder("Show"), SessionActivity.Processed);

            string corrupt = Path.Combine(_root, "corrupt.json");
            File.WriteAllText(corrupt, "{ not json");
            store.Load(corrupt);
            Assert.Equal(0, store.Count);

            store.Load(Path.Combine(_root, "missing.json"));
            Assert.Equal(0, store.Count);
        }

        [Theory]
        [InlineData("Processing \"Alien\"", SessionActivity.Processed)]
        [InlineData("Processing All TV Shows", SessionActivity.Processed)]
        [InlineData("Fetching Selected Movies", SessionActivity.Fetched)]
        [InlineData("Stripping All Seasons", SessionActivity.Stripped)]
        [InlineData("Reloading", SessionActivity.None)]
        [InlineData(null, SessionActivity.None)]
        public void KindOfOperation_ReadsTheOperationName(string? name, SessionActivity expected) =>
            Assert.Equal(expected, SessionActivityRecorder.KindOfOperation(name));
    }
}
