using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Asks for a new search term (and optionally a year or an exact TMDB / TVDB id) when a search found nothing, or when the user
    /// always wants to type it. The year and id start out as whatever is already known about the item, for the user to keep or clear. Searching is the only way out that keeps what was typed: Skip and Cancel hand back the term and
    /// year the dialog opened with.
    /// </summary>
    public sealed partial class PromptForSearchTermViewModel : DialogViewModel
    {
        private readonly string? _originalTerm;
        private readonly string? _originalYear;

        public PromptForSearchTermViewModel(string searchObjectName, string? term, string? year, bool forced, bool canSkip, bool isMovieSearch, string? idOrSlug = null)
        {
            string item = isMovieSearch ? "Movie" : "TV Show";

            SearchObjectName = searchObjectName;
            Message = forced ? String.Empty : String.Format("No {0}s were found...", item);
            TermLabel = String.Format("Enter {0} Name : ", item);
            IdLabel = isMovieSearch ? "TMDB ID:" : "TVDB ID / Slug:";
            CanSkip = canSkip;

            _originalTerm = term;
            _originalYear = year;
            Term = term;
            Year = year;
            IdOrSlug = idOrSlug;

            // Closing the window without choosing counts as Skip when the caller allows skipping, so a batch carries on.
            Decision = canSkip ? DecisionType.Skip : DecisionType.Cancel;
        }

        public string SearchObjectName { get; }

        public string Message { get; }

        public string TermLabel { get; }

        public string IdLabel { get; }

        public bool CanSkip { get; }

        [ObservableProperty]
        public partial string? Term { get; set; }

        [ObservableProperty]
        public partial string? Year { get; set; }

        [ObservableProperty]
        public partial string? IdOrSlug { get; set; }

        public DecisionType Decision { get; private set; }

        /// <summary>The term to search for: what was typed after Search, otherwise what the dialog opened with.</summary>
        public string? ResultTerm => Decision == DecisionType.Continue ? Term : _originalTerm;

        public string? ResultYear => Decision == DecisionType.Continue ? Year : _originalYear;

        [RelayCommand]
        private void Search()
        {
            Decision = DecisionType.Continue;
            Close(true);
        }

        [RelayCommand]
        private void Skip()
        {
            Decision = DecisionType.Skip;
            Close(false);
        }

        [RelayCommand]
        private void Cancel()
        {
            Decision = DecisionType.Cancel;
            Close(false);
        }
    }
}
