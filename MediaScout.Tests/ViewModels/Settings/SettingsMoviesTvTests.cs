using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Settings;
using Xunit;

namespace MediaScout.Tests
{
    // The Movies and TV Shows panels of the Settings dialog, driven through their view models with settings held in memory.
    public class SettingsMoviesTvTests
    {
        private readonly WeakReferenceMessenger _messenger = new();
        private readonly FakeSettingsInteraction _interaction = new();

        private MoviesSettingsViewModel Movies(InMemorySettingsStore store) => new(store, _messenger, _interaction);

        private TVShowsSettingsViewModel TV(InMemorySettingsStore store) => new(store, _messenger, _interaction);

        private static void Set(object viewModel, string property, object? value) => viewModel.GetType().GetProperty(property)!.SetValue(viewModel, value);

        private static object? Read(object viewModel, string property) => viewModel.GetType().GetProperty(property)!.GetValue(viewModel);

        #region Movies

        [Theory]
        [InlineData("GetMoviePosters")]
        [InlineData("GetMovieFilePosters")]
        [InlineData("MoveMovieFiles")]
        [InlineData("RenameMovieFiles")]
        [InlineData("SaveMovieActors")]
        [InlineData("SaveMovieCrew")]
        [InlineData("FetchTechnicalInfo")]
        [InlineData("DownloadAllMoviePosters")]
        [InlineData("DownloadAllMovieBackdrops")]
        public void Movies_EveryTickBoxShowsAndSavesItsSetting(string setting)
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With(setting, true);
            MoviesSettingsViewModel vm = Movies(store);

            Assert.Equal(true, Read(vm, setting));
            Set(vm, setting, false);

            Assert.Equal(false, store[setting]);
            Assert.Equal(1, store.SaveCount);
        }

        [Fact]
        public void Movies_DownloadAllImages_TicksAndClearsThePosterAndBackdropOptionsWithIt()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("DownloadAllMovieImages", false).With("DownloadAllMoviePosters", false).With("DownloadAllMovieBackdrops", false);
            MoviesSettingsViewModel vm = Movies(store);
            ChangeLog changes = new(vm);

            vm.DownloadAllMovieImages = true;

            Assert.True(vm.DownloadAllMoviePosters);
            Assert.True(vm.DownloadAllMovieBackdrops);
            Assert.True(changes.Saw(nameof(vm.DownloadAllMoviePosters)));

            vm.DownloadAllMovieImages = false;

            Assert.False(vm.DownloadAllMoviePosters);
            Assert.False(vm.DownloadAllMovieBackdrops);
        }

        [Fact]
        public void Movies_ClearingOnePosterOption_LeavesTheAllImagesTickAlone()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("DownloadAllMovieImages", true).With("DownloadAllMoviePosters", true);
            MoviesSettingsViewModel vm = Movies(store);

            vm.DownloadAllMoviePosters = false;

            Assert.Equal(true, store["DownloadAllMovieImages"]);
        }

        [Fact]
        public void Movies_FormatsAreHeldWhileTypedAndSavedOnCommit()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("MovieFileNameFormat", "{0}").With("MovieFolderNameFormat", "{0}");
            MoviesSettingsViewModel vm = Movies(store);

            vm.MovieFileNameFormat = "{0} ({1})";
            vm.MovieFolderNameFormat = "{0} [{1}]";

            Assert.Equal("{0}", store["MovieFileNameFormat"]);
            Assert.Equal(0, store.SaveCount);

            vm.CommitPending();

            Assert.Equal("{0} ({1})", store["MovieFileNameFormat"]);
            Assert.Equal("{0} [{1}]", store["MovieFolderNameFormat"]);
        }

        [Fact]
        public void Movies_Examples_FollowWhatIsTypedBeforeItIsSaved()
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With("MovieFileNameFormat", "{0}").With("MovieFolderNameFormat", "{0}");
            MoviesSettingsViewModel vm = Movies(store);
            ChangeLog changes = new(vm);
            Assert.Equal("Movie Name.ext", vm.MovieFileNameExample);
            Assert.Equal("Movie Name", vm.MovieFolderNameExample);

            vm.MovieFileNameFormat = "{0} ({1}) {2}";
            vm.MovieFolderNameFormat = "{0} ({1})";

            Assert.Equal("Movie Name (2009) 1080p.ext", vm.MovieFileNameExample);
            Assert.Equal("Movie Name (2009)", vm.MovieFolderNameExample);
            Assert.True(changes.Saw(nameof(vm.MovieFileNameExample)));
            Assert.True(changes.Saw(nameof(vm.MovieFolderNameExample)));
        }

        [Theory]
        [InlineData("{")]
        [InlineData("{0 (")]
        [InlineData("{9}")]
        public void Movies_Examples_SayInvalidForAFormatThatCannotBeUsed(string format)
        {
            MoviesSettingsViewModel vm = Movies(new InMemorySettingsStore().With("MovieFileNameFormat", "{0}").With("MovieFolderNameFormat", "{0}"));

            vm.MovieFileNameFormat = format;
            vm.MovieFolderNameFormat = format;

            Assert.Equal("invalid", vm.MovieFileNameExample);
            Assert.Equal("invalid", vm.MovieFolderNameExample);
        }

        [Fact]
        public void Movies_AnEmptyFolderFormat_HasNoExample()
        {
            MoviesSettingsViewModel vm = Movies(new InMemorySettingsStore().With("MovieFolderNameFormat", "{0}"));

            vm.MovieFolderNameFormat = string.Empty;

            Assert.Equal("invalid", vm.MovieFolderNameExample);
        }

        [Fact]
        public void Movies_TheTechnicalSamplesAreSanitisedTheWayARealRenameDoes()
        {
            MoviesSettingsViewModel vm = Movies(new InMemorySettingsStore().With("MovieFileNameFormat", "{4}").With("FileNameReplaceChar", FileSystemHelper.EncodeFilenameReplaceChar("_")));

            // "2.40:1" contains a colon, which a real rename never leaves in a name.
            Assert.DoesNotContain(":", vm.MovieFileNameExample);
        }

        [Fact]
        public void Movies_Folders_ShowTheSavedList()
        {
            InMemorySettingsStore store = new();
            store.SetList("MovieFolders", ["D:\\Movies", "E:\\More"]);

            MoviesSettingsViewModel vm = Movies(store);

            Assert.Equal(["D:\\Movies", "E:\\More"], vm.MovieFolders);
        }

        [Fact]
        public void Movies_SetFolders_SavesTheNewListAndAnnouncesIt()
        {
            InMemorySettingsStore store = new();
            store.SetList("MovieFolders", ["D:\\Old"]);
            MessageLog<MovieFoldersChangedMessage> log = MessageLog<MovieFoldersChangedMessage>.Watch(_messenger);
            MoviesSettingsViewModel vm = Movies(store);
            _interaction.EditedFolders = ["D:\\New", "E:\\Newer"];

            vm.SetMovieFoldersCommand.Execute(null);

            Assert.Equal([true], _interaction.FolderEditorsOpened);
            Assert.Equal(["D:\\New", "E:\\Newer"], store.GetList("MovieFolders"));
            Assert.Equal(["D:\\New", "E:\\Newer"], vm.MovieFolders);
            Assert.Equal(1, store.SaveCount);
            Assert.Equal(1, log.Count);
        }

        [Fact]
        public void Movies_SetFolders_CancelledChangesNothing()
        {
            InMemorySettingsStore store = new();
            store.SetList("MovieFolders", ["D:\\Old"]);
            MessageLog<MovieFoldersChangedMessage> log = MessageLog<MovieFoldersChangedMessage>.Watch(_messenger);
            MoviesSettingsViewModel vm = Movies(store);
            _interaction.EditedFolders = null;

            vm.SetMovieFoldersCommand.Execute(null);

            Assert.Equal(["D:\\Old"], vm.MovieFolders);
            Assert.Equal(0, store.SaveCount);
            Assert.Equal(0, log.Count);
        }

        [Fact]
        public void Movies_Reload_ReadsTheFoldersAgain()
        {
            InMemorySettingsStore store = new();
            store.SetList("MovieFolders", ["D:\\Old"]);
            MoviesSettingsViewModel vm = Movies(store);

            store.SetList("MovieFolders", ["F:\\Other"]);
            vm.Reload();

            Assert.Equal(["F:\\Other"], vm.MovieFolders);
        }

        #endregion

        #region TV Shows

        [Theory]
        [InlineData("GetSeriesPosters")]
        [InlineData("GetSeasonPosters")]
        [InlineData("GetEpisodePosters")]
        [InlineData("MoveTVFiles")]
        [InlineData("RenameTVFiles")]
        [InlineData("SaveTVActors")]
        [InlineData("SaveTVCrew")]
        [InlineData("FetchTVTechnicalInfo")]
        [InlineData("DownloadAllTVPosters")]
        [InlineData("DownloadAllTVBackdrops")]
        [InlineData("DownloadAllTVBanners")]
        [InlineData("DownloadAllTVSeasonPosters")]
        [InlineData("DownloadAllTVSeasonBackdrops")]
        [InlineData("DownloadAllTVSeasonBanners")]
        public void TV_EveryTickBoxShowsAndSavesItsSetting(string setting)
        {
            InMemorySettingsStore store = new InMemorySettingsStore().With(setting, true);
            TVShowsSettingsViewModel vm = TV(store);

            Assert.Equal(true, Read(vm, setting));
            Set(vm, setting, false);

            Assert.Equal(false, store[setting]);
            Assert.Equal(1, store.SaveCount);
        }

        [Fact]
        public void TV_DownloadAllImages_TicksAndClearsAllSixOptionsWithIt()
        {
            string[] children =
            [
                "DownloadAllTVPosters", "DownloadAllTVBackdrops", "DownloadAllTVBanners",
                "DownloadAllTVSeasonPosters", "DownloadAllTVSeasonBackdrops", "DownloadAllTVSeasonBanners",
            ];
            InMemorySettingsStore store = new InMemorySettingsStore().With("DownloadAllTVImages", false);
            foreach (string child in children)
            {
                store.With(child, false);
            }

            TVShowsSettingsViewModel vm = TV(store);

            vm.DownloadAllTVImages = true;
            Assert.All(children, child => Assert.Equal(true, store[child]));

            vm.DownloadAllTVImages = false;
            Assert.All(children, child => Assert.Equal(false, store[child]));
        }

        [Fact]
        public void TV_TextBoxesAreHeldWhileTypedAndSavedOnCommit()
        {
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("TVFileNameFormat", "{0}").With("TVFolderNameFormat", "{0}").With("SeasonFolderName", "Season").With("SpecialsFolderName", "Specials")
                .With("SeasonNameFormat", "Season {1}").With("SpecialNameFormat", "Specials");
            TVShowsSettingsViewModel vm = TV(store);

            vm.TVFileNameFormat = "{0} - {2}";
            vm.TVFolderNameFormat = "{0} ({1})";
            vm.SeasonFolderName = "S";
            vm.SpecialsFolderName = "Extras";
            vm.SeasonNameFormat = "Series {1}";
            vm.SpecialNameFormat = "Extras";

            Assert.Equal("{0}", store["TVFileNameFormat"]);
            Assert.Equal(0, store.SaveCount);

            vm.CommitPending();

            Assert.Equal("{0} - {2}", store["TVFileNameFormat"]);
            Assert.Equal("{0} ({1})", store["TVFolderNameFormat"]);
            Assert.Equal("S", store["SeasonFolderName"]);
            Assert.Equal("Extras", store["SpecialsFolderName"]);
            Assert.Equal("Series {1}", store["SeasonNameFormat"]);
            Assert.Equal("Extras", store["SpecialNameFormat"]);
        }

        [Fact]
        public void TV_Examples_WithTheApplicationDefaults()
        {
            TVShowsSettingsViewModel vm = TV(SettingsDefaults.CreateStore());

            Assert.Equal("Series Name - 1x03 - Episode Name.ext", vm.TVRenameExample);
            Assert.NotEqual("invalid", vm.TVFolderRenameExample);
            Assert.NotEqual("invalid", vm.SeasonNameFormatExample);
            Assert.NotEqual("invalid", vm.SpecialNameFormatExample);
        }

        [Fact]
        public void TV_Examples_FollowWhatIsTyped()
        {
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("TVFileNameFormat", "{0}").With("TVFolderNameFormat", "{0}").With("SeasonNameFormat", "Season {1}").With("SpecialNameFormat", "Specials")
                .With("SeasonNumZeroPadding", "0").With("EpisodeNumZeroPadding", "2").With("SeasonFolderNumZeroPadding", "0");
            TVShowsSettingsViewModel vm = TV(store);
            ChangeLog changes = new(vm);

            vm.TVFolderNameFormat = "{0} ({1})";
            vm.SeasonNameFormat = "Season {1} ({2})";
            vm.SpecialNameFormat = "Specials ({2}-{3})";
            vm.TVFileNameFormat = "{0} - {1}x{3} - {2}";

            Assert.Equal("Series Name (2010)", vm.TVFolderRenameExample);
            Assert.Equal("Season 1 (2010)", vm.SeasonNameFormatExample);
            Assert.Equal("Specials (2010-2011)", vm.SpecialNameFormatExample);
            Assert.Equal("Series Name - 1x03 - Episode Name.ext", vm.TVRenameExample);
            Assert.True(changes.Saw(nameof(vm.TVRenameExample)));
            Assert.True(changes.Saw(nameof(vm.TVFolderRenameExample)));
            Assert.True(changes.Saw(nameof(vm.SeasonNameFormatExample)));
            Assert.True(changes.Saw(nameof(vm.SpecialNameFormatExample)));
        }

        [Fact]
        public void TV_TheZeroPaddingBoxesShapeTheExamples()
        {
            InMemorySettingsStore store = new InMemorySettingsStore()
                .With("TVFileNameFormat", "{1}x{3}").With("SeasonNameFormat", "Season {1}").With("SpecialNameFormat", "Special {1}")
                .With("SeasonNumZeroPadding", "0").With("EpisodeNumZeroPadding", "2").With("SeasonFolderNumZeroPadding", "0")
                .With("TVFolderNameFormat", "{0}");
            TVShowsSettingsViewModel vm = TV(store);
            ChangeLog changes = new(vm);

            vm.SeasonNumZeroPadding = "2";
            vm.EpisodeNumZeroPadding = "3";
            vm.SeasonFolderNumZeroPadding = "2";

            Assert.Equal("01x003.ext", vm.TVRenameExample);
            Assert.Equal("Season 01", vm.SeasonNameFormatExample);
            Assert.Equal("Special 00", vm.SpecialNameFormatExample);
            Assert.True(changes.Saw(nameof(vm.TVRenameExample)));
            Assert.True(changes.Saw(nameof(vm.SeasonNameFormatExample)));
        }

        [Theory]
        [InlineData("{")]
        [InlineData("{0 (")]
        [InlineData("{12}")]
        public void TV_Examples_SayInvalidForAFormatThatCannotBeUsed(string format)
        {
            TVShowsSettingsViewModel vm = TV(SettingsDefaults.CreateStore());

            vm.TVFileNameFormat = format;
            vm.TVFolderNameFormat = format;
            vm.SeasonNameFormat = format;
            vm.SpecialNameFormat = format;

            Assert.Equal("invalid", vm.TVRenameExample);
            Assert.Equal("invalid", vm.TVFolderRenameExample);
            Assert.Equal("invalid", vm.SeasonNameFormatExample);
            Assert.Equal("invalid", vm.SpecialNameFormatExample);
        }

        [Theory]
        [InlineData("")]
        [InlineData("x")]
        [InlineData("2.5")]
        public void TV_AZeroPaddingThatIsHalfTypedHasNoExample_UntilItIsFixed(string typed)
        {
            TVShowsSettingsViewModel vm = TV(SettingsDefaults.CreateStore());
            string before = vm.TVRenameExample;

            vm.SeasonNumZeroPadding = typed;
            vm.EpisodeNumZeroPadding = typed;
            Assert.Equal("invalid", vm.TVRenameExample);

            vm.SeasonNumZeroPadding = "0";
            vm.EpisodeNumZeroPadding = "2";
            Assert.Equal(before, vm.TVRenameExample);
        }

        [Theory]
        [InlineData("SeasonNumZeroPadding", "0")]
        [InlineData("SeasonFolderNumZeroPadding", "0")]
        [InlineData("EpisodeNumZeroPadding", "2")]
        public void TV_APaddingThatIsNotAWholeNumberRevertsToTheSavedValue(string setting, string saved)
        {
            InMemorySettingsStore store = SettingsDefaults.CreateStore().With(setting, saved);
            TVShowsSettingsViewModel vm = TV(store);
            ChangeLog changes = new(vm);

            foreach (string bad in new[] { "abc", "-1", "", "1.5", " " })
            {
                Set(vm, setting, bad);
                Assert.Equal(bad, Read(vm, setting));

                vm.CommitPending();

                Assert.Equal(saved, store[setting]); // never saved
                Assert.Equal(saved, Read(vm, setting)); // and the box shows the saved value again
                Assert.True(changes.Saw(setting));
            }
        }

        [Theory]
        [InlineData("SeasonNumZeroPadding", "0")]
        [InlineData("SeasonFolderNumZeroPadding", "0")]
        [InlineData("EpisodeNumZeroPadding", "2")]
        public void TV_AWholeNumberPaddingIsSaved(string setting, string saved)
        {
            InMemorySettingsStore store = SettingsDefaults.CreateStore().With(setting, saved);
            TVShowsSettingsViewModel vm = TV(store);

            Set(vm, setting, "3");
            vm.CommitPending();

            Assert.Equal("3", store[setting]);
        }

        [Fact]
        public void TV_Folders_ShowTheSavedList_AndSetFoldersSavesAndAnnouncesTheNewOne()
        {
            InMemorySettingsStore store = new();
            store.SetList("TVFolders", ["T:\\Shows"]);
            MessageLog<TVFoldersChangedMessage> log = MessageLog<TVFoldersChangedMessage>.Watch(_messenger);
            TVShowsSettingsViewModel vm = TV(store);
            Assert.Equal(["T:\\Shows"], vm.TVFolders);
            _interaction.EditedFolders = ["T:\\A", "T:\\B"];

            vm.SetTVFoldersCommand.Execute(null);

            Assert.Equal([false], _interaction.FolderEditorsOpened);
            Assert.Equal(["T:\\A", "T:\\B"], store.GetList("TVFolders"));
            Assert.Equal(["T:\\A", "T:\\B"], vm.TVFolders);
            Assert.Equal(1, log.Count);
        }

        [Fact]
        public void TV_SetFolders_CancelledChangesNothing()
        {
            InMemorySettingsStore store = new();
            store.SetList("TVFolders", ["T:\\Shows"]);
            MessageLog<TVFoldersChangedMessage> log = MessageLog<TVFoldersChangedMessage>.Watch(_messenger);
            TVShowsSettingsViewModel vm = TV(store);
            _interaction.EditedFolders = null;

            vm.SetTVFoldersCommand.Execute(null);

            Assert.Equal(["T:\\Shows"], vm.TVFolders);
            Assert.Equal(0, log.Count);
        }

        [Fact]
        public void TV_Reload_ReadsTheFoldersAgainAndForgetsAnUnsavedEdit()
        {
            InMemorySettingsStore store = SettingsDefaults.CreateStore();
            store.SetList("TVFolders", ["T:\\Shows"]);
            TVShowsSettingsViewModel vm = TV(store);
            vm.SeasonFolderName = "typed";

            store.SetList("TVFolders", ["U:\\Other"]);
            vm.Reload();

            Assert.Equal(["U:\\Other"], vm.TVFolders);
            Assert.NotEqual("typed", vm.SeasonFolderName);
        }

        #endregion
    }
}
