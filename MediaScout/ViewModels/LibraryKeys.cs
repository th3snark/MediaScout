using System.Windows.Input;
using MediaScout.Enums;

namespace MediaScout.ViewModels
{
    /// <summary>What a key press does on the TV Shows or Movies tab.</summary>
    public enum LibraryKeyAction
    {
        None,

        /// <summary>Ctrl+E: move to the search box above the list.</summary>
        FocusSearch,

        /// <summary>Enter: go one level deeper into what is selected.</summary>
        OpenSelected,

        /// <summary>Delete: strip what is selected.</summary>
        StripSelected,

        /// <summary>Backspace: go one level up.</summary>
        GoUp,
    }

    /// <summary>
    /// The keyboard rules of the two tabs: Ctrl+E searches, Enter goes one level deeper, Backspace one level up and Delete strips
    /// what is selected. The window asks, then does what the answer says. <c>hasOpenTarget</c> and <c>hasStripTarget</c> say
    /// whether something is selected at the level being shown for that key.
    /// </summary>
    public static class LibraryKeys
    {
        public static LibraryKeyAction ForTV(Key key, bool onlyCtrlHeld, TVShowDetailView view, bool hasOpenTarget, bool hasStripTarget) => key switch
        {
            Key.E when onlyCtrlHeld => LibraryKeyAction.FocusSearch,
            Key.Enter when hasOpenTarget && view is TVShowDetailView.Detail or TVShowDetailView.Seasons => LibraryKeyAction.OpenSelected,
            Key.Delete when hasStripTarget && view is TVShowDetailView.Detail or TVShowDetailView.Seasons => LibraryKeyAction.StripSelected,
            Key.Back when view is TVShowDetailView.Seasons or TVShowDetailView.Episodes => LibraryKeyAction.GoUp,
            _ => LibraryKeyAction.None,
        };

        public static LibraryKeyAction ForMovies(Key key, bool onlyCtrlHeld, MovieDetailView view, bool hasMovieSelected) => key switch
        {
            Key.E when onlyCtrlHeld => LibraryKeyAction.FocusSearch,
            Key.Enter when hasMovieSelected && view == MovieDetailView.Detail => LibraryKeyAction.OpenSelected,
            Key.Delete when hasMovieSelected && view is MovieDetailView.Detail or MovieDetailView.FileGallery => LibraryKeyAction.StripSelected,
            Key.Back when view == MovieDetailView.FileGallery => LibraryKeyAction.GoUp,
            _ => LibraryKeyAction.None,
        };
    }
}
