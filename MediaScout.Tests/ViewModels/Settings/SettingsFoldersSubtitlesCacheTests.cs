using System;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // The Folder Monitoring, Subtitles and Cache panels of the Settings dialog, driven through their view models.
    public sealed class SettingsFoldersSubtitlesCacheTests : IDisposable
    {
        private readonly WeakReferenceMessenger _messenger = new();
        private readonly FakeSettingsHost _host = new();
        private readonly FakeSettingsInteraction _interaction = new();
        private readonly string _root = Path.Combine(Path.GetTempPath(), "MediaScoutSettings_" + Guid.NewGuid().ToString("N"));

        public SettingsFoldersSubtitlesCacheTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }

        private string Folder(string name)
        {
            string path = Path.Combine(_root, name);
            Directory.CreateDirectory(path);
            return path;
        }

        private static void WriteFile(string path, int bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, new byte[bytes]);
        }

        #region Folder monitoring

        private FolderMonitoringSettingsViewModel Monitoring(InMemorySettingsStore store) => new(store, _messenger, _interaction);

        [Fact]
        public void Monitoring_ShowsTheSavedFolders_AndOnlyTicksAWatcherWhoseFolderExists()
        {
            string tv = Folder("tv");
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("TVDropBoxLocation", tv).With("MovieDropBoxLocation", Path.Combine(_root, "missing"))
                .With("TVFSWatcher", true).With("MovieFSWatcher", true);

            FolderMonitoringSettingsViewModel vm = Monitoring(store);

            Assert.Equal(tv, vm.TVDropBoxLocation);
            Assert.True(vm.CanMonitorTVFolder);
            Assert.True(vm.TVFSWatcher);
            Assert.False(vm.CanMonitorMovieFolder);
            Assert.False(vm.MovieFSWatcher); // saved as on, but there is no folder to watch
        }

        [Fact]
        public void Monitoring_AFolderIsHeldWhileTyped_ThenSavedAndAnnouncedOnce_AndSwitchesMonitoringOn()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("TVDropBoxLocation", string.Empty).With("MovieDropBoxLocation", string.Empty);
            MessageLog<TVDropBoxPathChangedMessage> log = MessageLog<TVDropBoxPathChangedMessage>.Watch(_messenger);
            FolderMonitoringSettingsViewModel vm = Monitoring(store);
            Assert.False(vm.CanMonitorTVFolder);
            string tv = Folder("incoming");

            vm.TVDropBoxLocation = tv;

            Assert.Equal(string.Empty, store["TVDropBoxLocation"]);
            Assert.False(vm.CanMonitorTVFolder); // not until it is saved

            vm.CommitPending();

            Assert.Equal(tv, store["TVDropBoxLocation"]);
            Assert.True(vm.CanMonitorTVFolder);
            Assert.Equal(tv, log.Single().NewPath);

            vm.TVDropBoxLocation = tv;
            vm.CommitPending();
            Assert.Equal(1, log.Count);
        }

        [Fact]
        public void Monitoring_MovieFolder_IsSavedAndAnnouncedToo()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("MovieDropBoxLocation", string.Empty);
            MessageLog<MovieDropBoxPathChangedMessage> log = MessageLog<MovieDropBoxPathChangedMessage>.Watch(_messenger);
            FolderMonitoringSettingsViewModel vm = Monitoring(store);
            string movies = Folder("movies");

            vm.MovieDropBoxLocation = movies;
            vm.CommitPending();

            Assert.Equal(movies, store["MovieDropBoxLocation"]);
            Assert.True(vm.CanMonitorMovieFolder);
            Assert.Equal(movies, log.Single().NewPath);
        }

        [Fact]
        public void Monitoring_TheWatchTicks_AnnounceTheChange_AndLeaveSavingToTheMainWindow()
        {
            string tv = Folder("tv");
            string movies = Folder("movies");
            InMemorySettingsStore store = new InMemorySettingsStore().With("TVDropBoxLocation", tv).With("MovieDropBoxLocation", movies).With("TVFSWatcher", false).With("MovieFSWatcher", false);
            MessageLog<TVFSWatcherEnabledChangedMessage> tvLog = MessageLog<TVFSWatcherEnabledChangedMessage>.Watch(_messenger);
            MessageLog<MovieFSWatcherEnabledChangedMessage> movieLog = MessageLog<MovieFSWatcherEnabledChangedMessage>.Watch(_messenger);
            FolderMonitoringSettingsViewModel vm = Monitoring(store);
            ChangeLog changes = new(vm);

            vm.TVFSWatcher = true;
            vm.TVFSWatcher = true;
            vm.MovieFSWatcher = true;
            vm.MovieFSWatcher = false;

            Assert.Equal([true], tvLog.Messages.ConvertAll(m => m.Enabled));
            Assert.Equal([true, false], movieLog.Messages.ConvertAll(m => m.Enabled));
            Assert.True(changes.Saw(nameof(vm.TVFSWatcher)));
            Assert.Equal(false, store["TVFSWatcher"]); // the main window saves it, in response to the message
            Assert.Equal(0, store.SaveCount);
        }

        [Fact]
        public void Monitoring_BrowseSavesThePickedFolder_AndStartsFromTheCurrentOne()
        {
            string current = Folder("current");
            string picked = Folder("picked");
            InMemorySettingsStore store = new InMemorySettingsStore().With("TVDropBoxLocation", current).With("MovieDropBoxLocation", string.Empty);
            MessageLog<TVDropBoxPathChangedMessage> log = MessageLog<TVDropBoxPathChangedMessage>.Watch(_messenger);
            FolderMonitoringSettingsViewModel vm = Monitoring(store);
            _interaction.FolderPicks.Enqueue(picked);

            vm.BrowseTVDropBoxCommand.Execute(null);

            Assert.Equal(("Select TV Shows DropBox folder", current), _interaction.FolderBrowsed.Single());
            Assert.Equal(picked, store["TVDropBoxLocation"]);
            Assert.Equal(picked, vm.TVDropBoxLocation);
            Assert.Equal(1, log.Count);
        }

        [Fact]
        public void Monitoring_BrowseForMovies_AndACancelledBrowseChangesNothing()
        {
            string picked = Folder("movies");
            InMemorySettingsStore store = new InMemorySettingsStore().With("MovieDropBoxLocation", "old");
            FolderMonitoringSettingsViewModel vm = Monitoring(store);

            _interaction.FolderPicks.Enqueue(null);
            vm.BrowseMovieDropBoxCommand.Execute(null);
            Assert.Equal("old", store["MovieDropBoxLocation"]);

            _interaction.FolderPicks.Enqueue(picked);
            vm.BrowseMovieDropBoxCommand.Execute(null);

            Assert.Equal("Select Movies DropBox folder", _interaction.FolderBrowsed[1].Description);
            Assert.Equal(picked, store["MovieDropBoxLocation"]);
        }

        [Fact]
        public void Monitoring_Reload_ChecksTheFoldersAgain()
        {
            string tv = Folder("tv");
            InMemorySettingsStore store = new InMemorySettingsStore().With("TVDropBoxLocation", Path.Combine(_root, "later")).With("TVFSWatcher", true);
            FolderMonitoringSettingsViewModel vm = Monitoring(store);
            Assert.False(vm.CanMonitorTVFolder);

            store.With("TVDropBoxLocation", tv);
            vm.Reload();

            Assert.True(vm.CanMonitorTVFolder);
            Assert.True(vm.TVFSWatcher);
        }

        #endregion

        #region Subtitles

        private SubtitlesSettingsViewModel Subtitles(InMemorySettingsStore store) => new(store, _messenger, _interaction);

        [Theory]
        [InlineData("DownloadMovieSubtitles")]
        [InlineData("DownloadTVSubtitles")]
        [InlineData("DownloadForcedSubtitles")]
        [InlineData("DownloadSdhSubtitles")]
        [InlineData("AutoSelectSubtitle")]
        [InlineData("SubtitleExcludeMachineTranslated")]
        public void Subtitles_EveryTickBoxShowsAndSavesItsSetting(string setting)
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With(setting, true);
            SubtitlesSettingsViewModel vm = Subtitles(store);

            Assert.Equal(true, vm.GetType().GetProperty(setting)!.GetValue(vm));
            vm.GetType().GetProperty(setting)!.SetValue(vm, false);

            Assert.Equal(false, store[setting]);
        }

        [Fact]
        public void Subtitles_TextBoxesAreSavedOnCommit()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("AllowedSubtitles", "srt").With("SubtitleLanguages", "en");
            SubtitlesSettingsViewModel vm = Subtitles(store);

            vm.AllowedSubtitles = "srt;ass";
            vm.SubtitleLanguages = "en,fr";
            Assert.Equal("srt", store["AllowedSubtitles"]);

            vm.CommitPending();

            Assert.Equal("srt;ass", store["AllowedSubtitles"]);
            Assert.Equal("en,fr", store["SubtitleLanguages"]);
        }

        [Theory]
        [InlineData("en,fr,de", "")]
        [InlineData("EN, fr", "")]
        [InlineData("", "")]
        [InlineData("en,,fr", "")]
        [InlineData("en,xx", "Not a recognized ISO 639-1 code: xx")]
        [InlineData("por,jpn", "Not a recognized ISO 639-1 code: por, jpn")]
        [InlineData("xx,XX,xx", "Not a recognized ISO 639-1 code: xx")]
        public void Subtitles_Languages_NameTheCodesThatAreNotReal(string typed, string expected)
        {
            SubtitlesSettingsViewModel vm = Subtitles(new InMemorySettingsStore().With("SubtitleLanguages", "en"));
            ChangeLog changes = new(vm);

            vm.SubtitleLanguages = typed;

            Assert.Equal(expected, vm.SubtitleLanguagesValidation);
            if (typed != "en")
            {
                Assert.True(changes.Saw(nameof(vm.SubtitleLanguagesValidation)));
            }
        }

        [Fact]
        public void Subtitles_LanguageHelp_ListsTheTenCommonLanguages()
        {
            string text = SubtitlesSettingsViewModel.LanguageReferenceText;

            Assert.Contains("en  English", text);
            Assert.Contains("ko  Korean", text);
            Assert.Contains("10 most common:", text);
            Assert.Equal(10, text.Split(Environment.NewLine).SkipWhile(line => line != "10 most common:").Skip(1).Count());
        }

        [Fact]
        public void Subtitles_StorageLocation_SavesAndShowsTheFolderPickerOnlyForCustomFolder()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("SubtitleStorageLocation", "NextToVideo");
            SubtitlesSettingsViewModel vm = Subtitles(store);
            ChangeLog changes = new(vm);
            Assert.False(vm.IsCustomFolderSelected);

            vm.SubtitleStorageLocation = "CustomFolder";

            Assert.Equal("CustomFolder", store["SubtitleStorageLocation"]);
            Assert.True(vm.IsCustomFolderSelected);
            Assert.True(changes.Saw(nameof(vm.IsCustomFolderSelected)));

            vm.SubtitleStorageLocation = string.Empty; // what a drop-down with nothing selected writes
            vm.SubtitleStorageLocation = null!;
            Assert.Equal("CustomFolder", store["SubtitleStorageLocation"]);

            vm.SubtitleStorageLocation = "NextToVideo";
            Assert.False(vm.IsCustomFolderSelected);
        }

        [Fact]
        public void Subtitles_BrowseSavesThePickedCustomFolder_StartingFromTheCurrentOneWhenItExists()
        {
            string current = Folder("subs");
            InMemorySettingsStore store = new InMemorySettingsStore().With("CustomSubtitleFolder", current);
            SubtitlesSettingsViewModel vm = Subtitles(store);
            string picked = Folder("elsewhere");
            _interaction.FolderPicks.Enqueue(picked);

            vm.BrowseCustomSubtitleFolderCommand.Execute(null);

            Assert.Equal(("Select Custom Subtitle Folder", current), _interaction.FolderBrowsed.Single());
            Assert.Equal(picked, store["CustomSubtitleFolder"]);
            Assert.Equal(picked, vm.CustomSubtitleFolder);
        }

        [Fact]
        public void Subtitles_BrowseStartsFromTheProfileFolderWhenTheCustomOneIsGone_AndCancelChangesNothing()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("CustomSubtitleFolder", Path.Combine(_root, "gone"));
            SubtitlesSettingsViewModel vm = Subtitles(store);

            vm.BrowseCustomSubtitleFolderCommand.Execute(null);

            Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), _interaction.FolderBrowsed.Single().Start);
            Assert.Equal(Path.Combine(_root, "gone"), store["CustomSubtitleFolder"]);
        }

        [Fact]
        public void Subtitles_OpenFolderAndOpenGuide_GoThroughTheInteraction()
        {
            SubtitlesSettingsViewModel vm = Subtitles(new InMemorySettingsStore().With("CustomSubtitleFolder", "X:\\Subs"));

            vm.OpenCustomSubtitleFolderCommand.Execute(null);
            vm.OpenLanguageCodesGuideCommand.Execute(null);

            Assert.Equal(["X:\\Subs"], _interaction.FoldersOpened);
            Assert.Equal(["https://mediascout.e2e4.co.uk/documentation/subtitle-languages/"], _interaction.UrlsOpened);
        }

        #endregion

        #region Cache

        private CacheSettingsViewModel Cache(InMemorySettingsStore store) => new(store, _messenger, _host, _interaction);

        [Theory]
        [InlineData(0L, "0 B")]
        [InlineData(1L, "1 B")]
        [InlineData(1023L, "1023 B")]
        [InlineData(1024L, "1 KB")]
        [InlineData(1536L, "1.5 KB")]
        [InlineData(1048576L, "1 MB")]
        [InlineData(1073741824L, "1 GB")]
        [InlineData(1099511627776L, "1024 GB")]
        public void Cache_FormatByteCount_PicksTheUnit(long bytes, string expected) =>
            Assert.Equal(expected, CacheSettingsViewModel.FormatByteCount(bytes));

        [Fact]
        public void Cache_CountsWhatTheCacheAndPeopleFoldersHold()
        {
            string cache = Folder("cache");
            WriteFile(Path.Combine(cache, "MovieCache", "a.json"), 100);
            WriteFile(Path.Combine(cache, "MovieCache", "sub", "b.json"), 200);
            WriteFile(Path.Combine(cache, "TVCache", "c.json"), 2048);
            string people = Folder("people");
            WriteFile(Path.Combine(people, "x.jpg"), 1536);
            _host.CacheDirectory = cache;

            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", people));

            Assert.Equal(cache, vm.CacheLocation);
            Assert.Equal("Movie Cache: 2 files, 300 B", vm.MovieCacheStats);
            Assert.Equal("TV Show Cache: 1 files, 2 KB", vm.TVCacheStats);
            Assert.Equal("Total: 3 files, 2.29 KB", vm.TotalCacheStats);
            Assert.Equal("1 files, 1.5 KB", vm.ImagesByNameStats);
        }

        [Fact]
        public void Cache_MissingFolders_CountAsEmpty()
        {
            _host.CacheDirectory = Path.Combine(_root, "nowhere");

            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", Path.Combine(_root, "none")));

            Assert.Equal("Movie Cache: 0 files, 0 B", vm.MovieCacheStats);
            Assert.Equal("Total: 0 files, 0 B", vm.TotalCacheStats);
            Assert.Equal("0 files, 0 B", vm.ImagesByNameStats);
        }

        [Fact]
        public void Cache_Clear_EmptiesTheCacheThroughTheMainWindow_ThenCountsAgain()
        {
            string cache = Folder("cache");
            string movieFile = Path.Combine(cache, "MovieCache", "a.json");
            WriteFile(movieFile, 500);
            _host.CacheDirectory = cache;
            _host.WhenCacheEmptied = () => File.Delete(movieFile);
            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", string.Empty));
            ChangeLog changes = new(vm);
            Assert.Equal("Movie Cache: 1 files, 500 B", vm.MovieCacheStats);

            vm.EmptyCacheCommand.Execute(null);

            Assert.Equal(1, _host.CacheEmptied);
            Assert.Equal("Movie Cache: 0 files, 0 B", vm.MovieCacheStats);
            Assert.True(changes.Saw(nameof(vm.MovieCacheStats)));
        }

        [Fact]
        public void Cache_Open_AsksTheMainWindowToOpenTheCacheFolder()
        {
            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", string.Empty));

            vm.OpenCacheCommand.Execute(null);

            Assert.Equal(1, _host.CacheOpened);
        }

        [Fact]
        public void Cache_PeopleImagesTick_Saves()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("ImagesByNameEnabled", false).With("ImagesByNameLocation", string.Empty);
            CacheSettingsViewModel vm = Cache(store);

            vm.ImagesByNameEnabled = true;

            Assert.Equal(true, store["ImagesByNameEnabled"]);
        }

        [Fact]
        public void Cache_BrowseSavesThePickedFolder_AndCountsWhatIsInIt()
        {
            string picked = Folder("people");
            WriteFile(Path.Combine(picked, "a.jpg"), 10);
            InMemorySettingsStore store = new InMemorySettingsStore().With("ImagesByNameLocation", string.Empty);
            CacheSettingsViewModel vm = Cache(store);
            _interaction.FolderPicks.Enqueue(picked);

            vm.BrowseImagesByNameCommand.Execute(null);

            Assert.Equal("Select Images By Name folder", _interaction.FolderBrowsed.Single().Description);
            Assert.Equal(picked, store["ImagesByNameLocation"]);
            Assert.Equal("1 files, 10 B", vm.ImagesByNameStats);
        }

        [Fact]
        public void Cache_BrowseCancelledChangesNothing()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("ImagesByNameLocation", "old");
            CacheSettingsViewModel vm = Cache(store);

            vm.BrowseImagesByNameCommand.Execute(null);

            Assert.Equal("old", store["ImagesByNameLocation"]);
        }

        [Fact]
        public void Cache_ClearPeopleImages_AsksFirst_ThenRemovesFilesAndSubfolders()
        {
            string people = Folder("people");
            WriteFile(Path.Combine(people, "a.jpg"), 10);
            WriteFile(Path.Combine(people, "deeper", "b.jpg"), 20);
            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", people));

            _interaction.ConfirmAnswer = false;
            vm.ClearImagesByNameCommand.Execute(null);
            Assert.Equal(2, Directory.GetFiles(people, "*", SearchOption.AllDirectories).Length);

            _interaction.ConfirmAnswer = true;
            vm.ClearImagesByNameCommand.Execute(null);

            Assert.Empty(Directory.GetFileSystemEntries(people));
            Assert.Equal("0 files, 0 B", vm.ImagesByNameStats);
            Assert.Equal(2, _interaction.Questions.Count);
        }

        [Fact]
        public void Cache_ClearPeopleImages_WithNoFolderDoesNotEvenAsk()
        {
            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", Path.Combine(_root, "missing")));

            vm.ClearImagesByNameCommand.Execute(null);

            Assert.Empty(_interaction.Questions);
        }

        [Fact]
        public void Cache_OpenPeopleImages_OpensTheFolder()
        {
            CacheSettingsViewModel vm = Cache(new InMemorySettingsStore().With("ImagesByNameLocation", "P:\\People"));

            vm.OpenImagesByNameCommand.Execute(null);

            Assert.Equal(["P:\\People"], _interaction.FoldersOpened);
        }

        [Fact]
        public void Cache_ACommittedFolderChange_RefreshesTheCounts()
        {
            string people = Folder("people");
            WriteFile(Path.Combine(people, "a.jpg"), 5);
            InMemorySettingsStore store = new InMemorySettingsStore().With("ImagesByNameLocation", string.Empty);
            CacheSettingsViewModel vm = Cache(store);

            vm.ImagesByNameLocation = people;
            Assert.Equal("0 files, 0 B", vm.ImagesByNameStats); // counted once saved, not as it is typed
            vm.CommitPending();

            Assert.Equal("1 files, 5 B", vm.ImagesByNameStats);
        }

        #endregion
    }
}
