using System;
using System.Collections.Generic;
using System.IO;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.ViewModels.Dialogs;
using Xunit;

namespace MediaScout.Tests
{
    // The naming-overrides dialog's logic - what it loads, what it previews and warns, and what Save and Clear write - with no window.
    public class TitleOverridesViewModelTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutOverridesVm_" + Guid.NewGuid().ToString("N"));
        private readonly List<string> _errors = [];

        public TitleOverridesViewModelTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private static NamingPreviewSample Sample() => new()
        {
            Title = "Storyville",
            Year = "2003",
            SeasonNumber = 2023,
            SeasonStartYear = "2023",
            SeasonEndYear = "2023",
            SpecialsStartYear = "2003",
            SpecialsEndYear = "2023",
            EpisodeName = "A Long Episode Name",
            CurrentFolderName = "Storyville",
        };

        // What Clear Overrides asked, and how it is answered.
        private readonly List<string> _questions = [];
        private bool _answer = true;

        private bool Confirm(string question)
        {
            _questions.Add(question);
            return _answer;
        }

        private TitleOverridesViewModel Tv(string matchedId = "88", NamingPreviewSample? sample = null) =>
            new("Storyville", _dir, matchedId, isTv: true, sample ?? Sample(), _errors.Add, Confirm) { RecycleRemovedFile = false };

        private TitleOverridesViewModel Movie(string matchedId = "949") =>
            new("Heat", _dir, matchedId, isTv: false, Sample(), _errors.Add, Confirm) { RecycleRemovedFile = false };

        [Fact]
        public void ANewTitle_StartsWithBlankFormats_AndPreviewsTheGlobalOnes()
        {
            TitleOverridesViewModel vm = Tv();

            Assert.Equal(string.Empty, vm.FolderFormat);
            Assert.Equal(string.Empty, vm.SeasonFormat);
            Assert.Contains("(global)", vm.SeasonPreview);
            Assert.Contains("on disk now: Storyville", vm.FolderPreview);
            Assert.False(vm.HasInactiveNotice);
            Assert.False(vm.HasSeasonWarning);
        }

        [Fact]
        public void TheIntroNamesTheTitle_AndTheTokenHelpMatchesTheKindOfTitle()
        {
            Assert.Contains("\"Storyville\"", Tv().Intro);
            Assert.StartsWith("Folder: {0} Series Name", Tv().TokenHelp);
            Assert.StartsWith("{0} Title, {1} Year, {2} Resolution", Movie().TokenHelp);
            Assert.True(Tv().IsTv);
            Assert.False(Movie().IsTv);
        }

        [Fact]
        public void AFilledFormat_PreviewsItsOwnResult_NextToTheGlobalOne()
        {
            TitleOverridesViewModel vm = Tv();

            vm.SeasonFormat = "{1}";

            Assert.StartsWith("Ex: 2023", vm.SeasonPreview);
            Assert.Contains("(global:", vm.SeasonPreview);
        }

        [Fact]
        public void ABrokenFormat_PreviewsAsInvalid_WithoutAWarning()
        {
            TitleOverridesViewModel vm = Tv();

            vm.SeasonFormat = "Season {1";

            Assert.Contains("invalid", vm.SeasonPreview);
            Assert.False(vm.HasSeasonWarning);
        }

        [Fact]
        public void ASeasonFormatWithoutTheSeasonNumber_WarnsUntilItIsPutBack()
        {
            TitleOverridesViewModel vm = Tv();

            vm.SeasonFormat = "{0} ({2})";
            Assert.True(vm.HasSeasonWarning);
            Assert.False(string.IsNullOrEmpty(vm.SeasonWarning));

            vm.SeasonFormat = "Season {1}";
            Assert.False(vm.HasSeasonWarning);
        }

        [Fact]
        public void ASpecialsFormatTheListCannotRecognise_Warns()
        {
            TitleOverridesViewModel vm = Tv();

            vm.SpecialFormat = "Extras";
            Assert.True(vm.HasSpecialWarning);

            vm.SpecialFormat = "Specials";
            Assert.False(vm.HasSpecialWarning);
        }

        [Fact]
        public void ABlankOverrideNeverWarns()
        {
            TitleOverridesViewModel vm = Tv();
            vm.SeasonFormat = "{0} ({2})";

            vm.SeasonFormat = "   ";

            Assert.False(vm.HasSeasonWarning);
        }

        [Fact]
        public void ATitleWithSampleYears_GetsTheApproximateYearsNote_ButAMovieDoesNot()
        {
            NamingPreviewSample approximate = new() { Title = "Storyville", YearsApproximate = true };

            Assert.True(Tv(sample: approximate).HasPreviewNote);
            Assert.False(Tv().HasPreviewNote);
            Assert.False(new TitleOverridesViewModel("Heat", _dir, "949", isTv: false, approximate, _errors.Add, Confirm).HasPreviewNote);
        }

        [Fact]
        public void SavingWritesTheTrimmedFormats_BoundToTheMatch_AndAccepts()
        {
            TitleOverridesViewModel vm = Tv();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.FolderFormat = "  {0} ({1})  ";
            vm.SeasonFormat = "Season {1}";
            vm.SpecialFormat = "   ";
            vm.FileFormat = "{0} - {1}x{3}";
            vm.SaveCommand.Execute(null);

            TitleOverrides saved = TitleOverridesStore.Load(_dir)!;
            Assert.Equal("88", saved.MatchedId);
            Assert.Equal("Storyville", saved.TitleAtSave);
            Assert.Equal("{0} ({1})", saved.TVFolderNameFormat);
            Assert.Equal("Season {1}", saved.SeasonNameFormat);
            Assert.Null(saved.SpecialNameFormat);
            Assert.Equal("{0} - {1}x{3}", saved.TVFileNameFormat);
            Assert.Equal([true], closed);
        }

        [Fact]
        public void SavingAMovie_WritesOnlyTheMovieFormats_AndKeepsTheTvOnesAlreadyInTheSidecar()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "949", SeasonNameFormat = "kept" });
            TitleOverridesViewModel vm = Movie();

            vm.FolderFormat = "{0} ({1})";
            vm.FileFormat = "{0}";
            vm.SaveCommand.Execute(null);

            TitleOverrides saved = TitleOverridesStore.Load(_dir)!;
            Assert.Equal("{0} ({1})", saved.MovieFolderNameFormat);
            Assert.Equal("{0}", saved.MovieFileNameFormat);
            Assert.Equal("kept", saved.SeasonNameFormat);
        }

        [Fact]
        public void AnExistingSidecar_IsLoadedIntoTheBoxes()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "88", TVFolderNameFormat = "{0}", SeasonNameFormat = "S{1}", SpecialNameFormat = "Extras", TVFileNameFormat = "{0} {3}" });

            TitleOverridesViewModel vm = Tv();

            Assert.Equal("{0}", vm.FolderFormat);
            Assert.Equal("S{1}", vm.SeasonFormat);
            Assert.Equal("Extras", vm.SpecialFormat);
            Assert.Equal("{0} {3}", vm.FileFormat);
            Assert.False(vm.HasInactiveNotice);
        }

        [Fact]
        public void OverridesSavedForADifferentMatch_ShowTheInactiveNotice()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "1", TitleAtSave = "Some Other Show", TVFolderNameFormat = "{0}" });

            TitleOverridesViewModel vm = Tv(matchedId: "88");

            Assert.True(vm.HasInactiveNotice);
            Assert.Contains("Some Other Show", vm.InactiveNotice);
            Assert.Equal("{0}", vm.FolderFormat);
        }

        [Fact]
        public void Clearing_AsksFirst_NamingTheTitleAndTheRecycleBin_ThenRemovesTheFile_AndAccepts()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "88", TVFolderNameFormat = "{0}" });
            TitleOverridesViewModel vm = Tv();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.ClearCommand.Execute(null);

            string question = Assert.Single(_questions);
            Assert.Contains("\"Storyville\"", question);
            Assert.Contains("Recycle Bin", question);
            Assert.Null(TitleOverridesStore.Load(_dir));
            Assert.Equal([true], closed);
        }

        [Fact]
        public void Clearing_Declined_KeepsTheFile_AndStaysOpen()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "88", TVFolderNameFormat = "{0}" });
            _answer = false;
            TitleOverridesViewModel vm = Tv();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.ClearCommand.Execute(null);

            Assert.Equal("{0}", TitleOverridesStore.Load(_dir)!.TVFolderNameFormat);
            Assert.Empty(closed);
        }

        [Fact]
        public void Clearing_WithNoOverridesSaved_AsksNothing_AndCloses()
        {
            TitleOverridesViewModel vm = Tv();
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;

            vm.ClearCommand.Execute(null);

            Assert.Empty(_questions);
            Assert.Equal([true], closed);
        }

        [Fact]
        public void SavingEveryBoxBlank_RemovesTheFile_WithoutAsking()
        {
            TitleOverridesStore.Save(_dir, new TitleOverrides { MatchedId = "88", TVFolderNameFormat = "{0}" });
            TitleOverridesViewModel vm = Tv();
            vm.FolderFormat = string.Empty;

            vm.SaveCommand.Execute(null);

            Assert.Null(TitleOverridesStore.Load(_dir));
            Assert.Empty(_questions);
        }

        [Fact]
        public void AFolderThatCannotBeWritten_ReportsTheError_AndStaysOpen()
        {
            string missing = Path.Combine(_dir, "missing", "folder");
            TitleOverridesViewModel vm = new("Storyville", missing, "88", isTv: true, Sample(), _errors.Add, Confirm);
            List<bool?> closed = [];
            vm.CloseRequested += closed.Add;
            vm.FolderFormat = "{0}";

            vm.SaveCommand.Execute(null);

            Assert.Single(_errors);
            Assert.Empty(closed);
        }
    }
}
