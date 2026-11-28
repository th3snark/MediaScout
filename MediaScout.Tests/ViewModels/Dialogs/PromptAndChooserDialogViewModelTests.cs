using System.Collections.Generic;
using System.Linq;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.Models.XML;
using MediaScout.ViewModels.Dialogs;
using Xunit;

namespace MediaScout.Tests
{
    // The decisions, validation and selection rules of the dialogs that now keep their state in a view model, exercised without
    // a window.
    public class PromptAndChooserDialogViewModelTests
    {
        private sealed class CloseRecorder
        {
            public List<bool?> Results { get; } = [];

            public CloseRecorder(DialogViewModel viewModel) => viewModel.CloseRequested += Results.Add;
        }

        #region Search term prompt

        [Fact]
        public void SearchPrompt_SearchKeepsWhatWasTyped_AndAccepts()
        {
            PromptForSearchTermViewModel vm = new("Heat", "heat", "1995", forced: false, canSkip: false, isMovieSearch: true);
            CloseRecorder closed = new(vm);

            vm.Term = "Heat (1995)";
            vm.Year = "1996";
            vm.IdOrSlug = "949";
            vm.SearchCommand.Execute(null);

            Assert.Equal(DecisionType.Continue, vm.Decision);
            Assert.Equal("Heat (1995)", vm.ResultTerm);
            Assert.Equal("1996", vm.ResultYear);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void SearchPrompt_CancelHandsBackTheOriginalTermAndYear()
        {
            PromptForSearchTermViewModel vm = new("Heat", "heat", "1995", forced: false, canSkip: false, isMovieSearch: true);
            CloseRecorder closed = new(vm);

            vm.Term = "something else";
            vm.Year = "2000";
            vm.CancelCommand.Execute(null);

            Assert.Equal(DecisionType.Cancel, vm.Decision);
            Assert.Equal("heat", vm.ResultTerm);
            Assert.Equal("1995", vm.ResultYear);
            Assert.Equal([false], closed.Results);
        }

        [Fact]
        public void SearchPrompt_StartsWithTheKnownYearAndId()
        {
            PromptForSearchTermViewModel vm = new("Heat", "heat", "1995", forced: true, canSkip: false, isMovieSearch: true, idOrSlug: "949");

            Assert.Equal("1995", vm.Year);
            Assert.Equal("949", vm.IdOrSlug);
        }

        [Fact]
        public void SearchPrompt_SkipDismissesAsSkip()
        {
            PromptForSearchTermViewModel vm = new("Heat", "heat", null, forced: false, canSkip: true, isMovieSearch: true);

            vm.SkipCommand.Execute(null);

            Assert.Equal(DecisionType.Skip, vm.Decision);
        }

        [Theory]
        [InlineData(true, DecisionType.Skip)]
        [InlineData(false, DecisionType.Cancel)]
        public void SearchPrompt_ClosingTheWindowCountsAsSkipOnlyWhenSkippingIsAllowed(bool canSkip, DecisionType expected)
        {
            PromptForSearchTermViewModel vm = new("Heat", "heat", null, forced: false, canSkip, isMovieSearch: true);

            Assert.Equal(expected, vm.Decision);
            Assert.Equal(canSkip, vm.CanSkip);
        }

        [Fact]
        public void SearchPrompt_WordsItselfForTheKindOfSearch()
        {
            PromptForSearchTermViewModel movie = new("Heat", null, null, forced: false, canSkip: false, isMovieSearch: true);
            PromptForSearchTermViewModel show = new("The Bridge", null, null, forced: true, canSkip: false, isMovieSearch: false);

            Assert.Equal("No Movies were found...", movie.Message);
            Assert.Equal("Enter Movie Name : ", movie.TermLabel);
            Assert.Equal("TMDB ID:", movie.IdLabel);
            Assert.Equal(string.Empty, show.Message);
            Assert.Equal("Enter TV Show Name : ", show.TermLabel);
            Assert.Equal("TVDB ID / Slug:", show.IdLabel);
        }

        #endregion

        #region Result chooser

        private static MovieXML[] Movies() =>
        [
            new() { ID = "949", Title = "Heat" },
            new() { ID = "950", Title = "Heat (2)" },
        ];

        [Fact]
        public void ResultChooser_StartsOnTheFirstResult_AndSelectingReturnsIt()
        {
            MovieXML[] movies = Movies();
            SelectResultViewModel vm = new("Heat", movies, isMovieSelection: true, canUserSkip: false);
            CloseRecorder closed = new(vm);

            Assert.Same(movies[0], vm.SelectedResult);
            Assert.Equal("Heat", vm.SearchObjectName);
            Assert.True(vm.SelectCommand.CanExecute(null));

            vm.SelectedResult = movies[1];
            vm.SelectCommand.Execute(null);

            Assert.Equal(DecisionType.Continue, vm.Decision);
            Assert.Same(movies[1], vm.Selected);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void ResultChooser_WithNothingToChooseFrom_CannotSelect_AndKeepsThePlaceholderTitle()
        {
            SelectResultViewModel vm = new("Heat", [], isMovieSelection: true, canUserSkip: false);

            Assert.False(vm.SelectCommand.CanExecute(null));
            Assert.Equal("Item Name", vm.SearchObjectName);
        }

        [Fact]
        public void ResultChooser_SelectingBecomesPossibleOnceSomethingIsChosen()
        {
            SelectResultViewModel vm = new("Heat", null, isMovieSelection: true, canUserSkip: false);
            int changes = 0;
            vm.SelectCommand.CanExecuteChanged += (_, _) => changes++;

            vm.SelectedResult = Movies()[0];

            Assert.True(vm.SelectCommand.CanExecute(null));
            Assert.True(changes > 0);
        }

        [Fact]
        public void ResultChooser_SearchAgainSkipAndCancelEachSayWhatTheyAre()
        {
            SelectResultViewModel again = new("Heat", Movies(), true, true);
            again.SearchAgainCommand.Execute(null);
            Assert.Equal(DecisionType.SearchAgain, again.Decision);

            SelectResultViewModel skip = new("Heat", Movies(), true, true);
            skip.SkipCommand.Execute(null);
            Assert.Equal(DecisionType.Skip, skip.Decision);

            SelectResultViewModel cancel = new("Heat", Movies(), true, true);
            cancel.CancelCommand.Execute(null);
            Assert.Equal(DecisionType.Cancel, cancel.Decision);
            Assert.Null(cancel.Selected);
        }

        [Theory]
        [InlineData(true, DecisionType.Skip)]
        [InlineData(false, DecisionType.Cancel)]
        public void ResultChooser_ClosingTheWindowCountsAsSkipOnlyWhenSkippingIsAllowed(bool canSkip, DecisionType expected)
        {
            Assert.Equal(expected, new SelectResultViewModel("Heat", Movies(), true, canSkip).Decision);
        }

        [Fact]
        public void ResultChooser_IsLoadingUntilTheListIsShown()
        {
            SelectResultViewModel vm = new("Heat", Movies(), true, false);
            Assert.True(vm.IsLoading);
            Assert.False(vm.IsReady);

            vm.IsLoading = false;

            Assert.True(vm.IsReady);
        }

        [Fact]
        public void ResultChooser_WordsItselfForMoviesAndShows()
        {
            Assert.Equal("Movie Search Results", new SelectResultViewModel("x", null, true, false).WindowTitle);
            Assert.Equal("Open In TMDb", new SelectResultViewModel("x", null, true, false).OpenOnlineHeader);
            Assert.Equal("TV Show Search Results", new SelectResultViewModel("x", null, false, false).WindowTitle);
            Assert.Equal("Open In TVDb", new SelectResultViewModel("x", null, false, false).OpenOnlineHeader);
        }

        [Fact]
        public void ResultChooser_OnlineUrl_PointsAtTheRightSite()
        {
            Assert.Equal("https://www.themoviedb.org/movie/949", SelectResultViewModel.OnlineUrl(new MovieXML { ID = "949" }));
            Assert.Equal("https://www.thetvdb.com/dereferrer/series/246121", SelectResultViewModel.OnlineUrl(new TVShowXML { ID = "246121" }));
            Assert.Null(SelectResultViewModel.OnlineUrl(new MovieXML { ID = null }));
            Assert.Null(SelectResultViewModel.OnlineUrl("not a result"));
            Assert.Null(SelectResultViewModel.OnlineUrl(null));
        }

        #endregion

        #region Title chooser

        [Fact]
        public void TitleChooser_OffersTheTitleThenItsAlternatives_StartingOnTheTitle()
        {
            MovieXML movie = new() { Title = "Heat", AlternativeTitles = ["Eiskalte Leidenschaft", "Heat (1995)"] };

            TitleSelectionViewModel vm = new(movie);

            Assert.Equal(["Heat", "Eiskalte Leidenschaft", "Heat (1995)"], vm.Titles);
            Assert.Equal("Heat", vm.SelectedTitle);
        }

        [Fact]
        public void TitleChooser_ForATvShow_OffersTheTitleThenTheOtherNames_StartingOnTheTitle()
        {
            TVShowXML show = new() { Title = "The Bridge (2011)", AlternativeTitles = ["Bron (2011)", "Broen"] };

            TitleSelectionViewModel vm = new(show);

            Assert.Equal(["The Bridge (2011)", "Bron (2011)", "Broen"], vm.Titles);
            Assert.Equal("The Bridge (2011)", vm.SelectedTitle);
        }

        [Fact]
        public void TitleChooser_ForATvShow_CancelGoesBackToTheShowsOwnTitle()
        {
            TitleSelectionViewModel vm = new(new TVShowXML { Title = "The Bridge (2011)", AlternativeTitles = ["Broen"] });
            CloseRecorder closed = new(vm);

            vm.SelectedTitle = "Broen";
            vm.CancelCommand.Execute(null);

            Assert.Equal("The Bridge (2011)", vm.SelectedTitle);
            Assert.Equal([false], closed.Results);
        }

        [Fact]
        public void TitleChooser_OkKeepsTheChosenTitle_AndAccepts()
        {
            TitleSelectionViewModel vm = new(new MovieXML { Title = "Heat", AlternativeTitles = ["Eiskalte Leidenschaft"] });
            CloseRecorder closed = new(vm);

            vm.SelectedTitle = "Eiskalte Leidenschaft";
            vm.OkCommand.Execute(null);

            Assert.Equal("Eiskalte Leidenschaft", vm.SelectedTitle);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void TitleChooser_CancelGoesBackToTheMoviesOwnTitle()
        {
            TitleSelectionViewModel vm = new(new MovieXML { Title = "Heat", AlternativeTitles = ["Eiskalte Leidenschaft"] });
            CloseRecorder closed = new(vm);

            vm.SelectedTitle = "Eiskalte Leidenschaft";
            vm.CancelCommand.Execute(null);

            Assert.Equal("Heat", vm.SelectedTitle);
            Assert.Equal([false], closed.Results);
        }

        #endregion

        #region Save preset as

        private static SavePresetAsViewModel NewPreset(string[] existing, bool overwrite = true, List<string>? asked = null) =>
            new(existing, name =>
            {
                asked?.Add(name);
                return overwrite;
            });

        [Fact]
        public void SavePreset_ABlankName_IsRefusedWithAMessage_AndKeepsTheDialogOpen()
        {
            SavePresetAsViewModel vm = NewPreset([]);
            CloseRecorder closed = new(vm);

            vm.Name = "   ";
            vm.SaveCommand.Execute(null);

            Assert.Equal("Enter a name for the preset.", vm.ValidationMessage);
            Assert.True(vm.HasValidationMessage);
            Assert.Empty(closed.Results);
            Assert.Null(vm.PresetName);
        }

        [Fact]
        public void SavePreset_TheReservedDefaultName_IsRefused()
        {
            SavePresetAsViewModel vm = NewPreset([]);
            CloseRecorder closed = new(vm);

            vm.Name = "Default";
            vm.SaveCommand.Execute(null);

            Assert.Contains("reserved", vm.ValidationMessage);
            Assert.Empty(closed.Results);
        }

        [Fact]
        public void SavePreset_AGoodName_IsTrimmed_AndAccepted()
        {
            SavePresetAsViewModel vm = NewPreset([]);
            CloseRecorder closed = new(vm);

            vm.Name = "  Kodi only  ";
            vm.Description = "Just the NFO files";
            vm.SaveCommand.Execute(null);

            Assert.Equal("Kodi only", vm.PresetName);
            Assert.Equal("Just the NFO files", vm.PresetDescription);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void SavePreset_ANameThatAlreadyExists_AsksBeforeReplacing()
        {
            List<string> asked = [];
            SavePresetAsViewModel vm = NewPreset(["Kodi_only.json"], overwrite: false, asked);
            CloseRecorder closed = new(vm);

            vm.Name = "kodi only";
            vm.SaveCommand.Execute(null);

            Assert.Equal(["kodi only"], asked);
            Assert.Empty(closed.Results);
            Assert.Null(vm.PresetName);
        }

        [Fact]
        public void SavePreset_ReplacingAnExistingPreset_ProceedsWhenConfirmed()
        {
            SavePresetAsViewModel vm = NewPreset(["Kodi_only.json"], overwrite: true);
            CloseRecorder closed = new(vm);

            vm.Name = "Kodi only";
            vm.SaveCommand.Execute(null);

            Assert.Equal("Kodi only", vm.PresetName);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void SavePreset_ANewNameIsNotAskedAbout()
        {
            List<string> asked = [];
            SavePresetAsViewModel vm = NewPreset(["Other.json"], overwrite: false, asked);

            vm.Name = "Fresh";
            vm.SaveCommand.Execute(null);

            Assert.Empty(asked);
            Assert.Equal("Fresh", vm.PresetName);
        }

        [Fact]
        public void SavePreset_AFixedMessageClearsWhenTheNextSaveSucceeds_OnlyByClosing()
        {
            SavePresetAsViewModel vm = NewPreset([]);
            vm.SaveCommand.Execute(null);
            Assert.True(vm.HasValidationMessage);

            vm.Name = "Fresh";
            vm.SaveCommand.Execute(null);

            Assert.Equal("Fresh", vm.PresetName);
        }

        #endregion

        #region Subtitle chooser

        private static Subtitle Subtitle(string language, bool sdh = false, bool forced = false, bool hashMatch = false, bool ai = false, int downloads = 0, string? uploader = null) =>
            new()
            {
                Attributes = new SubtitleAttributes
                {
                    Language = language,
                    HearingImpaired = sdh,
                    ForeignPartsOnly = forced,
                    MovieHashMatch = hashMatch,
                    AiTranslated = ai,
                    DownloadCount = downloads,
                    Release = "The.Matrix.1999",
                    Uploader = uploader == null ? null : new SubtitleUploader { Name = uploader },
                },
            };

        [Fact]
        public void SubtitleChooser_FlattensEachResultIntoARow()
        {
            SubtitleSelectionViewModel vm = new("The Matrix", [Subtitle("en", hashMatch: true, downloads: 12, uploader: "someone"), Subtitle("fr", sdh: true), Subtitle("de", forced: true, ai: true)]);

            Assert.Equal("The Matrix", vm.ItemName);
            Assert.Equal(["en", "fr", "de"], vm.Rows.Select(r => r.Language));
            Assert.Equal(["Full", "SDH", "Forced"], vm.Rows.Select(r => r.Variant));
            Assert.True(vm.Rows[0].MatchesYourFile);
            Assert.Equal(12, vm.Rows[0].DownloadCount);
            Assert.Equal("someone", vm.Rows[0].Uploader);
            Assert.True(vm.Rows[2].MachineOrAiTranslated);
            Assert.False(vm.Rows[1].MachineOrAiTranslated);
        }

        [Fact]
        public void SubtitleChooser_SelectIsOnlyPossibleOnceARowIsChosen_AndReturnsItsSubtitle()
        {
            Subtitle chosen = Subtitle("fr");
            SubtitleSelectionViewModel vm = new("The Matrix", [Subtitle("en"), chosen]);
            CloseRecorder closed = new(vm);
            Assert.False(vm.SelectCommand.CanExecute(null));

            vm.SelectedRow = vm.Rows[1];
            Assert.True(vm.SelectCommand.CanExecute(null));
            vm.SelectCommand.Execute(null);

            Assert.Same(chosen, vm.Selected);
            Assert.Equal([true], closed.Results);
        }

        [Fact]
        public void SubtitleChooser_CancelChoosesNothing()
        {
            SubtitleSelectionViewModel vm = new("The Matrix", [Subtitle("en")]);
            CloseRecorder closed = new(vm);
            vm.SelectedRow = vm.Rows[0];

            vm.CancelCommand.Execute(null);

            Assert.Null(vm.Selected);
            Assert.Equal([false], closed.Results);
        }

        #endregion
    }
}
