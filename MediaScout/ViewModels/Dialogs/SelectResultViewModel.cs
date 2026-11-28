using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Models.XML;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Lets the user pick one of a search's results (movies or TV shows), search again, skip this title or cancel the whole run.
    /// </summary>
    public sealed partial class SelectResultViewModel : DialogViewModel
    {
        public SelectResultViewModel(string searchObjectName, object[]? results, bool isMovieSelection, bool canUserSkip)
        {
            WindowTitle = isMovieSelection ? "Movie Search Results" : "TV Show Search Results";
            OpenOnlineHeader = isMovieSelection ? "Open In TMDb" : "Open In TVDb";
            CanSkip = canUserSkip;
            Results = results;

            if (results != null && results.Length > 0)
            {
                SearchObjectName = searchObjectName;
                SelectedResult = results[0];
            }

            // Closing the window without choosing counts as Skip when the caller allows skipping, so a batch carries on.
            Decision = canUserSkip ? DecisionType.Skip : DecisionType.Cancel;
        }

        public string WindowTitle { get; }

        public string OpenOnlineHeader { get; }

        public bool CanSkip { get; }

        public object[]? Results { get; }

        /// <summary>The title being searched for; left as a placeholder when the search found nothing to choose from.</summary>
        public string SearchObjectName { get; } = "Item Name";

        /// <summary>True until the list has been shown; the list is switched off and a "Loading ..." badge covers it meanwhile.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsReady))]
        public partial bool IsLoading { get; set; } = true;

        public bool IsReady => !IsLoading;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SelectCommand))]
        public partial object? SelectedResult { get; set; }

        public DecisionType Decision { get; private set; }

        /// <summary>The chosen result; only set when the user selected one.</summary>
        public object? Selected { get; private set; }

        [RelayCommand(CanExecute = nameof(CanSelect))]
        private void Select()
        {
            Decision = DecisionType.Continue;
            Selected = SelectedResult;
            Close(true);
        }

        private bool CanSelect() => SelectedResult != null;

        [RelayCommand]
        private void SearchAgain()
        {
            Decision = DecisionType.SearchAgain;
            Close(false);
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

        /// <summary>The page for a result on TMDb (movies) or TVDb (shows), or null when it has no id.</summary>
        public static string? OnlineUrl(object? result) => result switch
        {
            MovieXML { ID: not null } movie => String.Format("https://www.themoviedb.org/movie/{0}", movie.ID),
            TVShowXML { ID: not null } tvShow => String.Format("https://www.thetvdb.com/dereferrer/series/{0}", tvShow.ID),
            _ => null,
        };
    }
}
