using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.Model;
using Person = MediaScout.MetadataService.TMDB.v3.Model.Person;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Models.XML;
using MediaScout.Services;
using MediaScout.Tests.Support;
using MediaScout.ViewModels.Dialogs;
using Xunit;

namespace MediaScout.Tests
{
    // The dialogs that choose a poster, backdrop, person picture or banner, driven through their view models.
    public sealed class ImageChoiceViewModelTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaScoutImages_" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _questions = [];
        private readonly List<string> _errors = [];
        private bool _answer = true;
        private IReadOnlyList<string>? _picked;

        public ImageChoiceViewModelTests() => Directory.CreateDirectory(_folder);

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }

        private string Touch(string name)
        {
            string path = Path.Combine(_folder, name);
            File.WriteAllBytes(path, [1, 2, 3]);
            return path;
        }

        private static PosterXML Remote(string name) => new() { PosterUri = "https://img/" + name, ThumbUri = "https://img/t_" + name, Resolution = "1000x1500" };

        /// <summary>Answers poster lookups from a script and records what was asked.</summary>
        private sealed class FakePosterList : IPosterListService
        {
            public PosterXML[]? Answer { get; set; }

            public List<string> Calls { get; } = [];

            public Task<PosterXML[]?> GetMoviePostersAsync(string movieId, bool backdrop, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls.Add($"movie:{movieId}:backdrop={backdrop}");
                return Task.FromResult(Answer);
            }

            public Task<PosterXML[]?> GetTvPostersAsync(string tvId, int seasonNumber, bool backdrop, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls.Add($"tv:{tvId}:season={seasonNumber}:backdrop={backdrop}");
                return Task.FromResult(Answer);
            }

            public Task<PosterXML[]?> GetTvBannersAsync(string tvId, int seasonNumber, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls.Add($"banners:{tvId}:season={seasonNumber}");
                return Task.FromResult(Answer);
            }
        }

        private readonly FakePosterList _posterList = new();

        // A test must not fill the user's Recycle Bin, so deletes here are real unless a test supplies its own (see DeleteLocalFile).
        private ChangeImageViewModel Image(bool isPoster = true, bool isMovie = true, int season = -1, Action<string>? deleteLocalFile = null) => new(
            _folder, "603", isMovie, season, isPoster, _posterList,
            question =>
            {
                _questions.Add(question);
                return _answer;
            },
            _errors.Add,
            () => _picked)
        {
            DeleteLocalFile = deleteLocalFile ?? File.Delete
        };

        private static CancellationToken Cancelled()
        {
            CancellationTokenSource cts = new();
            cts.Cancel();
            return cts.Token;
        }

        #region Change Poster / Backdrop

        [Fact]
        public async Task Image_ShowsWhatTheOnlineSourcesListAndOffersTheFirst()
        {
            _posterList.Answer = [Remote("a.jpg"), Remote("b.jpg")];
            ChangeImageViewModel vm = Image();
            Assert.Equal("Loading...", vm.RemoteStatus);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(2, vm.RemoteImages.Count);
            Assert.Same(vm.RemoteImages[0], vm.SelectedRemote);
            Assert.False(vm.IsRemoteStatusVisible);
            Assert.True(vm.CanDownloadAll);
            Assert.True(vm.CanChoose);
            Assert.True(vm.ChooseCommand.CanExecute(null));
        }

        [Fact]
        public async Task Image_AMovieAndATvShowAreLookedUpDifferently()
        {
            _posterList.Answer = [];

            await Image(isPoster: true, isMovie: true).LoadAsync(TestContext.Current.CancellationToken);
            await Image(isPoster: false, isMovie: false, season: 2).LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["movie:603:backdrop=False", "tv:603:season=2:backdrop=True"], _posterList.Calls);
        }

        [Theory]
        [InlineData(true, "No Posters Found", "No Local Posters found")]
        [InlineData(false, "No Backdrops Found", "No Local Backdrops found")]
        public async Task Image_WithNothingAnywhere_SaysSoAndCannotChoose(bool isPoster, string remoteMessage, string localMessage)
        {
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image(isPoster);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(remoteMessage, vm.RemoteStatus);
            Assert.True(vm.IsRemoteStatusVisible);
            Assert.Equal(localMessage, vm.LocalStatus);
            Assert.True(vm.IsLocalStatusVisible);
            Assert.False(vm.CanChoose);
            Assert.False(vm.CanDownloadAll);
            Assert.False(vm.ChooseCommand.CanExecute(null));
            Assert.Equal(isPoster ? "Select Poster" : "Select Backdrop", vm.ChooseButtonText);
        }

        [Fact]
        public async Task Image_PosterDialog_FindsTheFolderPictures()
        {
            Touch("folder.jpg");
            Touch("folder2.jpg");
            Touch("folder10.jpg");
            Touch("poster.jpg");
            Touch("fanart.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image(isPoster: true);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["folder.jpg", "folder10.jpg", "folder2.jpg"], vm.LocalImages.Select(p => p.FileName).Order());
            Assert.False(vm.IsLocalStatusVisible);
            Assert.True(vm.CanChoose); // a local picture is enough
        }

        [Fact]
        public async Task Image_BackdropDialog_FindsFanartAndBackdropPictures()
        {
            Touch("fanart.jpg");
            Touch("backdrop.jpg");
            Touch("backdrop3.jpg");
            Touch("folder.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image(isPoster: false);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["backdrop.jpg", "backdrop3.jpg", "fanart.jpg"], vm.LocalImages.Select(p => p.FileName).Order());
        }

        [Fact]
        public async Task Image_WithLocalPicturesAndNothingOnline_OffersTheFirstLocalOne()
        {
            Touch("folder.jpg");
            _posterList.Answer = [];
            ChangeImageViewModel vm = Image();

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Same(vm.LocalImages[0], vm.SelectedLocal);
            Assert.Null(vm.SelectedRemote);
            Assert.True(vm.ChooseCommand.CanExecute(null));
        }

        [Fact]
        public async Task Image_WhenOnlineImagesArrive_TheyAreOfferedInPlaceOfTheLocalOne()
        {
            Touch("folder.jpg");
            _posterList.Answer = [Remote("a.jpg")];
            ChangeImageViewModel vm = Image();

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Same(vm.RemoteImages[0], vm.SelectedRemote);
            Assert.Null(vm.SelectedLocal);
        }

        [Fact]
        public async Task Image_ChoosingOneGalleryClearsTheOther_SoThereIsOnlyEverOneChoice()
        {
            Touch("folder.jpg");
            _posterList.Answer = [Remote("a.jpg"), Remote("b.jpg")];
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);

            vm.SelectedLocal = vm.LocalImages[0];
            Assert.Null(vm.SelectedRemote);

            vm.SelectedRemote = vm.RemoteImages[1];
            Assert.Null(vm.SelectedLocal);
            Assert.Same(vm.RemoteImages[1], vm.SelectedRemote);

            vm.SelectedRemote = null; // clearing one does not bring the other back
            Assert.Null(vm.SelectedLocal);
            Assert.False(vm.ChooseCommand.CanExecute(null));
        }

        [Fact]
        public async Task Image_ACancelledLookup_EndsQuietlyAndShowsNothing()
        {
            _posterList.Answer = [Remote("a.jpg")];
            ChangeImageViewModel vm = Image();

            await vm.LoadAsync(Cancelled());

            Assert.Empty(vm.RemoteImages);
            Assert.Equal("Loading...", vm.RemoteStatus);
        }

        [Fact]
        public async Task Image_ChoosingAnOnlineImage_ReportsItAndAccepts()
        {
            _posterList.Answer = [Remote("a.jpg"), Remote("b.jpg")];
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;
            vm.SelectedRemote = vm.RemoteImages[1];

            vm.ChooseCommand.Execute(null);

            Assert.Equal(ImageWindowDecisionbType.PosterSelected, vm.Decision);
            Assert.Same(vm.RemoteImages[1], vm.ChosenRemote);
            Assert.Equal([true], closed);
        }

        [Fact]
        public async Task Image_ChoosingALocalPicture_ReportsItAndAccepts()
        {
            Touch("folder.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.ChooseCommand.Execute(null);

            Assert.Equal(ImageWindowDecisionbType.LocalPosterSelected, vm.Decision);
            Assert.Same(vm.LocalImages[0], vm.ChosenLocal);
            Assert.Equal([true], closed);
        }

        [Fact]
        public void Image_CancelAndDownloadAll_ReportTheirDecision()
        {
            ChangeImageViewModel cancelled = Image();
            List<bool?> cancelledClosed = [];
            cancelled.CloseRequested += cancelledClosed.Add;
            cancelled.CancelCommand.Execute(null);

            ChangeImageViewModel all = Image();
            List<bool?> allClosed = [];
            all.CloseRequested += allClosed.Add;
            all.DownloadAllCommand.Execute(null);

            Assert.Equal(ImageWindowDecisionbType.Cancel, cancelled.Decision);
            Assert.Equal([false], cancelledClosed);
            Assert.Equal(ImageWindowDecisionbType.DownloadAll, all.Decision);
            Assert.Equal([true], allClosed);
        }

        [Fact]
        public void Image_WithoutAnyChoiceTheDecisionIsCancel()
        {
            Assert.Equal(ImageWindowDecisionbType.Cancel, Image().Decision);
        }

        [Fact]
        public async Task Image_AddLocal_AddsThePickedFiles_AndHidesTheEmptyMessage()
        {
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            Assert.True(vm.IsLocalStatusVisible);
            _picked = [Touch("mine.jpg"), Touch("other.jpg")];

            vm.AddLocalCommand.Execute(null);

            Assert.Equal(["mine.jpg", "other.jpg"], vm.LocalImages.Select(p => p.FileName));
            Assert.False(vm.IsLocalStatusVisible);
            Assert.True(vm.CanChoose);
        }

        [Fact]
        public async Task Image_AddLocal_CancelledAddsNothing()
        {
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            _picked = null;

            vm.AddLocalCommand.Execute(null);

            Assert.Empty(vm.LocalImages);
        }

        [Fact]
        public async Task Image_DeleteSelectedLocal_AsksFirst_ThenDeletesTheFile()
        {
            string file = Touch("folder.jpg");
            Touch("folder2.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            vm.SelectedLocal = vm.LocalImages.Single(p => p.FileName == "folder.jpg");

            _answer = false;
            vm.DeleteSelectedLocalCommand.Execute(null);
            Assert.True(File.Exists(file));
            Assert.Equal(2, vm.LocalImages.Count);

            _answer = true;
            vm.DeleteSelectedLocalCommand.Execute(null);

            Assert.False(File.Exists(file));
            Assert.Equal(["folder2.jpg"], vm.LocalImages.Select(p => p.FileName));
            Assert.Contains("delete this local image", _questions[0]);
        }

        // Deleting a local picture goes through DeleteLocalFile, which is the Recycle Bin by default (a test cannot read the bin, so
        // it checks the view model hands the path over and says so in its question).
        [Fact]
        public async Task Image_DeleteSelectedLocal_HandsTheFileToTheDeleter_AndSaysItGoesToTheRecycleBin()
        {
            string file = Touch("folder.jpg");
            _posterList.Answer = null;
            List<string> handedOver = [];
            ChangeImageViewModel vm = Image(deleteLocalFile: handedOver.Add);
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            vm.SelectedLocal = vm.LocalImages.Single();

            vm.DeleteSelectedLocalCommand.Execute(null);

            Assert.Equal([file], handedOver);
            Assert.Empty(vm.LocalImages);
            Assert.Contains("Recycle Bin", _questions[0]);
            Assert.DoesNotContain("cannot be undone", _questions[0]);
        }

        [Fact]
        public async Task Image_DeleteAllLocal_HandsEveryFileToTheDeleter_AndSaysItGoesToTheRecycleBin()
        {
            string first = Touch("folder.jpg");
            string second = Touch("folder2.jpg");
            _posterList.Answer = null;
            List<string> handedOver = [];
            ChangeImageViewModel vm = Image(deleteLocalFile: handedOver.Add);
            await vm.LoadAsync(TestContext.Current.CancellationToken);

            vm.DeleteAllLocalCommand.Execute(null);

            Assert.Equal([first, second], handedOver.OrderBy(p => p, StringComparer.Ordinal));
            Assert.Contains("Recycle Bin", _questions[0]);
        }

        [Fact]
        public async Task Image_DeletingTheLastLocalPicture_ShowsTheEmptyMessageAgain()
        {
            Touch("folder.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            Assert.False(vm.IsLocalStatusVisible);

            vm.DeleteSelectedLocalCommand.Execute(null);

            Assert.Empty(vm.LocalImages);
            Assert.True(vm.IsLocalStatusVisible);
            Assert.Equal("No Local Posters found", vm.LocalStatus);
        }

        [Fact]
        public void Image_DeleteSelectedLocal_NeedsALocalPictureSelected()
        {
            ChangeImageViewModel vm = Image();

            Assert.False(vm.DeleteSelectedLocalCommand.CanExecute(null));
        }

        [Fact]
        public async Task Image_DeleteAllLocal_AsksFirst_ThenDeletesEveryFile()
        {
            string first = Touch("folder.jpg");
            string second = Touch("folder2.jpg");
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);

            _answer = false;
            vm.DeleteAllLocalCommand.Execute(null);
            Assert.True(File.Exists(first) && File.Exists(second));

            _answer = true;
            vm.DeleteAllLocalCommand.Execute(null);

            Assert.False(File.Exists(first) || File.Exists(second));
            Assert.Empty(vm.LocalImages);
            Assert.True(vm.IsLocalStatusVisible);
            Assert.Contains("delete all local images", _questions[0]);
        }

        [Fact]
        public async Task Image_DeleteAllLocal_WithNoneDoesNotEvenAsk()
        {
            _posterList.Answer = null;
            ChangeImageViewModel vm = Image();
            await vm.LoadAsync(TestContext.Current.CancellationToken);

            vm.DeleteAllLocalCommand.Execute(null);

            Assert.Empty(_questions);
        }

        #endregion

        #region Change Person Image

        private ChangePersonImageViewModel Person(ITMDBMetadataService tmdb, ITVDBMetadataService? tvdb = null, string? actorsId = null, bool isMovie = true) =>
            new("603", "Keanu Reeves", actorsId, isMovie, tmdb, tvdb ?? FakeService.Create<ITVDBMetadataService>(), _ => true, _errors.Add, () => null) { DeleteLocalFile = File.Delete };

        private static PersonImages Pictures(params (string Path, int W, int H)[] pictures) =>
            new() { Profiles = pictures.Select(p => new PersonImage { FilePath = p.Path, Width = p.W, Height = p.H }) };

        [Fact]
        public async Task Person_AMovieActor_IsFoundByNameAndTheirTmdbPicturesShown()
        {
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(
                ("SearchPersonAsync", Task.FromResult(new Page<Person> { Results = [new() { Id = 1, Name = "Someone Else" }, new() { Id = 6384, Name = "Keanu Reeves", ProfilePath = "/k.jpg" }] })),
                ("GetPersonImagesAsync", Task.FromResult(Pictures(("/a.jpg", 500, 750), ("/b.jpg", 1000, 1500)))));
            ChangePersonImageViewModel vm = Person(tmdb);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal("6384", vm.SelectedActor!.ID);
            Assert.Equal(["/a.jpg", "/b.jpg"], vm.RemoteImages.Select(i => i.PosterUri));
            Assert.Equal(["500x750", "1000x1500"], vm.RemoteImages.Select(i => i.Resolution));
            Assert.True(vm.CanDownloadAll);
            Assert.Same(vm.RemoteImages[0], vm.SelectedRemote);
        }

        [Fact]
        public async Task Person_NoSuchActor_SaysNoImagesFound()
        {
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("SearchPersonAsync", Task.FromResult(new Page<Person> { Results = [new() { Id = 1, Name = "Someone Else" }] })));
            ChangePersonImageViewModel vm = Person(tmdb);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Null(vm.SelectedActor);
            Assert.Equal("No Images Found", vm.RemoteStatus);
            Assert.True(vm.IsRemoteStatusVisible);
            Assert.False(vm.CanChoose);
        }

        [Fact]
        public async Task Person_ATvActor_GetsTheirTvdbThumbFirst_ThenWhateverTmdbHasUnderTheirName()
        {
            SeriesExtended series = new()
            {
                Id = 603,
                Name = "A Show",
                Characters = [new Character { Id = 9, PersonName = "Keanu Reeves", Name = "Neo", PersonImgURL = "https://tvdb/k.jpg" }],
            };
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>(("GetSeriesExtendedByIdAsync", Task.FromResult(series)));
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(
                ("SearchPersonAsync", Task.FromResult(new Page<Person> { Results = [new() { Id = 6384, Name = "Keanu Reeves" }] })),
                ("GetPersonImagesAsync", Task.FromResult(Pictures(("/tmdb.jpg", 400, 600)))));
            ChangePersonImageViewModel vm = Person(tmdb, tvdb, isMovie: false);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["https://tvdb/k.jpg", "/tmdb.jpg"], vm.RemoteImages.Select(i => i.PosterUri));
            Assert.Equal("Unknown Resolution", vm.RemoteImages[0].Resolution);
            Assert.False(vm.CanDownloadAll); // Download All is for movie cast and crew only
            Assert.NotNull(vm.DownloadAllToolTip);
            Assert.True(vm.CanChoose);
        }

        [Fact]
        public async Task Person_ATvActorTmdbDoesNotKnow_StillHasTheTvdbThumb()
        {
            SeriesExtended series = new() { Id = 603, Name = "A Show", Characters = [new Character { Id = 9, PersonName = "Keanu Reeves", PersonImgURL = "https://tvdb/k.jpg" }] };
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>(("GetSeriesExtendedByIdAsync", Task.FromResult(series)));
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("SearchPersonAsync", Task.FromResult(new Page<Person>())));
            ChangePersonImageViewModel vm = Person(tmdb, tvdb, isMovie: false);

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["https://tvdb/k.jpg"], vm.RemoteImages.Select(i => i.PosterUri));
        }

        [Fact]
        public void Person_TheMessagesAndToolTips_NameThePerson()
        {
            ChangePersonImageViewModel movie = Person(FakeService.Create<ITMDBMetadataService>());

            Assert.Equal("Use the selected image for Keanu Reeves", movie.ChooseToolTip);
            Assert.Null(movie.DownloadAllToolTip);
            Assert.Equal("Add Local Images", movie.LocalStatus);
            Assert.True(movie.IsLocalStatusVisible);
        }

        [Fact]
        public async Task Person_ACancelledLookup_EndsQuietly()
        {
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("SearchPersonAsync", Task.FromCanceled<Page<Person>>(Cancelled())));
            ChangePersonImageViewModel vm = Person(tmdb);

            await vm.LoadAsync(Cancelled());

            Assert.Empty(vm.RemoteImages);
        }

        [Fact]
        public async Task Person_ChoosingAnImage_ReportsTheImageAndTheActor()
        {
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(
                ("SearchPersonAsync", Task.FromResult(new Page<Person> { Results = [new() { Id = 6384, Name = "Keanu Reeves" }] })),
                ("GetPersonImagesAsync", Task.FromResult(Pictures(("/a.jpg", 500, 750)))));
            ChangePersonImageViewModel vm = Person(tmdb);
            await vm.LoadAsync(TestContext.Current.CancellationToken);

            vm.ChooseCommand.Execute(null);

            Assert.Equal(ImageWindowDecisionbType.PosterSelected, vm.Decision);
            Assert.Equal("/a.jpg", vm.ChosenRemote!.PosterUri);
            Assert.Equal("6384", vm.SelectedActor!.ID);
        }

        #endregion

        #region Change TV Banner

        private ChangeTVBannerViewModel Banner(int season = -1) => new("121361", _posterList, season);

        [Fact]
        public async Task Banner_ShowsTheBannersAndOffersTheFirst()
        {
            _posterList.Answer = [Remote("a.jpg"), Remote("b.jpg")];
            ChangeTVBannerViewModel vm = Banner(season: 3);
            Assert.Equal("Loading...", vm.Status);
            Assert.False(vm.ChooseCommand.CanExecute(null));

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal(["banners:121361:season=3"], _posterList.Calls);
            Assert.Equal(2, vm.Banners.Count);
            Assert.Same(vm.Banners[0], vm.SelectedBanner);
            Assert.False(vm.IsStatusVisible);
            Assert.True(vm.ChooseCommand.CanExecute(null));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task Banner_WithNone_SaysSo(bool emptyList)
        {
            _posterList.Answer = emptyList ? [] : null;
            ChangeTVBannerViewModel vm = Banner();

            await vm.LoadAsync(TestContext.Current.CancellationToken);

            Assert.Equal("No Banners Found", vm.Status);
            Assert.True(vm.IsStatusVisible);
            Assert.False(vm.ChooseCommand.CanExecute(null));
        }

        [Fact]
        public async Task Banner_ACancelledLookup_EndsQuietly()
        {
            _posterList.Answer = [Remote("a.jpg")];
            ChangeTVBannerViewModel vm = Banner();

            await vm.LoadAsync(Cancelled());

            Assert.Empty(vm.Banners);
            Assert.Equal("Loading...", vm.Status);
        }

        [Fact]
        public async Task Banner_Choose_ReportsTheBannerAndAccepts()
        {
            _posterList.Answer = [Remote("a.jpg"), Remote("b.jpg")];
            ChangeTVBannerViewModel vm = Banner();
            await vm.LoadAsync(TestContext.Current.CancellationToken);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;
            vm.SelectedBanner = vm.Banners[1];

            vm.ChooseCommand.Execute(null);

            Assert.Same(vm.Banners[1], vm.ChosenBanner);
            Assert.False(vm.DownloadAllRequested);
            Assert.Equal([true], closed);
        }

        [Fact]
        public void Banner_Cancel_DismissesWithNothingChosen()
        {
            ChangeTVBannerViewModel vm = Banner();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.CancelCommand.Execute(null);

            Assert.Null(vm.ChosenBanner);
            Assert.False(vm.DownloadAllRequested);
            Assert.Equal([false], closed);
        }

        [Fact]
        public void Banner_DownloadAll_DismissesButSaysItWasAskedFor()
        {
            ChangeTVBannerViewModel vm = Banner();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.DownloadAllCommand.Execute(null);

            Assert.True(vm.DownloadAllRequested);
            Assert.Null(vm.ChosenBanner);
            Assert.Equal([false], closed); // a dismissal, told apart from Cancel by the flag
        }

        #endregion
    }
}
