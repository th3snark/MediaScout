using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.Messages;

namespace MediaScout.ViewModels
{
    // Drives the bottom status bar's "Movies | Sorted: N | Unsorted: N" (TV Shows, or
    // "Transcript | Errors: N | Warnings: N | Messages: N") readout, scoped to whichever section
    // is currently the active AvalonDock content - see MainWindow's UpdateStatusBarActiveSection.
    // Movie/TV Show counts are recomputed in full from MovieListViewModel/TVShowListViewModel's
    // already-in-memory collections rather than maintained incrementally (contrast
    // TranscriptViewModel's own ErrorCount/WarningCount/MessageCount) - movie/show membership
    // changes are discrete, human-paced events here, not the high-frequency bursts that justified
    // incremental counters there. The Transcript counts are simply read straight from
    // TranscriptViewModel, which already maintains them incrementally itself.
    public partial class StatusBarViewModel : ObservableObject
    {
        private readonly MovieListViewModel _movieListViewModel;
        private readonly TVShowListViewModel _tvShowListViewModel;
        private readonly TranscriptViewModel _transcriptViewModel;

        private StatusBarSection _activeSection = StatusBarSection.None;

        public StatusBarViewModel(MovieListViewModel movieListViewModel, TVShowListViewModel tvShowListViewModel, TranscriptViewModel transcriptViewModel, IMessenger messenger)
        {
            _movieListViewModel = movieListViewModel;
            _tvShowListViewModel = tvShowListViewModel;
            _transcriptViewModel = transcriptViewModel;

            _movieListViewModel.PropertyChanged += MovieListViewModel_PropertyChanged;
            _tvShowListViewModel.PropertyChanged += TVShowListViewModel_PropertyChanged;
            // Safe to subscribe directly (unlike Movies/TVShows below) - TranscriptViewModel's
            // ErrorCount/WarningCount/MessageCount are only ever updated from MainWindow.
            // DisplayMessage/ClearTranscript, both of which already run on the UI thread (there is
            // no Task.Run-style background posting into TranscriptViewModel the way
            // ReloadAllMovies/ReloadAllTVShows bulk-add to Movies/TVShows).
            _transcriptViewModel.PropertyChanged += TranscriptViewModel_PropertyChanged;

            // ReloadAllMovies/ReloadAllTVShows add to Movies/TVShows on a background Task.Run
            // thread, so a CollectionChanged subscription here would fire off the UI thread and
            // crash the first time a reload runs - IsLoadingMovies/IsLoadingTVShows flip on the UI
            // thread, and these Messenger sends are already-established UI-thread-safe call sites
            // for every other add/remove/change to a Movie, its MovieFileCollection, a TVShow, or
            // an Episode (see MovieListViewModel/TVShowListViewModel), so they double as the
            // granular per-file trigger (e.g. one file sorted out of an "Unsorted Files" bucket)
            // that a Movies/TVShows-collection-level subscription would miss entirely.
            messenger.Register<StatusBarViewModel, MovieChangedMessage>(this, (r, m) => r.RefreshIfActive(StatusBarSection.Movies));
            messenger.Register<StatusBarViewModel, MovieFileChangedMessage>(this, (r, m) => r.RefreshIfActive(StatusBarSection.Movies));
            messenger.Register<StatusBarViewModel, TVShowChangedMessage>(this, (r, m) => r.RefreshIfActive(StatusBarSection.TVShows));
            messenger.Register<StatusBarViewModel, EpisodeChangedMessage>(this, (r, m) => r.RefreshIfActive(StatusBarSection.TVShows));
        }

        [ObservableProperty]
        public partial string SectionLabel { get; set; } = string.Empty;

        [ObservableProperty]
        public partial int SortedCount { get; set; }

        [ObservableProperty]
        public partial int UnsortedCount { get; set; }

        [ObservableProperty]
        public partial int ErrorCount { get; set; }

        [ObservableProperty]
        public partial int WarningCount { get; set; }

        [ObservableProperty]
        public partial int MessageCount { get; set; }

        // Explicit, mutually-exclusive display-group flags rather than deriving Sorted/Unsorted's
        // visibility from "not loading" - with three possible sections, "not loading" is also true
        // while Transcript is active, which would otherwise leave stale Movie/TV Show counts
        // showing underneath the Transcript items.
        [ObservableProperty]
        public partial bool ShowMovieTVStats { get; set; }

        [ObservableProperty]
        public partial bool ShowLoading { get; set; }

        [ObservableProperty]
        public partial bool ShowTranscriptStats { get; set; }

        public void SetActiveSection(StatusBarSection section)
        {
            _activeSection = section;
            Refresh();
        }

        private void MovieListViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MovieListViewModel.IsLoadingMovies))
            {
                RefreshIfActive(StatusBarSection.Movies);
            }
        }

        private void TVShowListViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(TVShowListViewModel.IsLoadingTVShows))
            {
                RefreshIfActive(StatusBarSection.TVShows);
            }
        }

        private void TranscriptViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(TranscriptViewModel.ErrorCount)
                or nameof(TranscriptViewModel.WarningCount)
                or nameof(TranscriptViewModel.MessageCount))
            {
                RefreshIfActive(StatusBarSection.Transcript);
            }
        }

        private void RefreshIfActive(StatusBarSection section)
        {
            if (_activeSection == section)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            switch (_activeSection)
            {
                case StatusBarSection.Movies:
                    {
                        SectionLabel = "Movies";
                        bool loading = _movieListViewModel.IsLoadingMovies;
                        SortedCount = _movieListViewModel.Movies.Count(m => !m.IsUnsortedFileCollection);
                        UnsortedCount = _movieListViewModel.Movies.Where(m => m.IsUnsortedFileCollection).Sum(m => m.MovieFileCollection!.Count);
                        ShowMovieTVStats = !loading;
                        ShowLoading = loading;
                        ShowTranscriptStats = false;
                        break;
                    }
                case StatusBarSection.TVShows:
                    {
                        SectionLabel = "TV Shows";
                        bool loading = _tvShowListViewModel.IsLoadingTVShows;
                        SortedCount = _tvShowListViewModel.TVShows.Count(t => !t.IsUnsortedEpisodeCollection);
                        UnsortedCount = _tvShowListViewModel.TVShows.Where(t => t.IsUnsortedEpisodeCollection).Sum(t => t.UnsortedEpisodeCollection?.Count ?? 0);
                        ShowMovieTVStats = !loading;
                        ShowLoading = loading;
                        ShowTranscriptStats = false;
                        break;
                    }
                case StatusBarSection.Transcript:
                    SectionLabel = "Transcript";
                    ErrorCount = _transcriptViewModel.ErrorCount;
                    WarningCount = _transcriptViewModel.WarningCount;
                    MessageCount = _transcriptViewModel.MessageCount;
                    ShowMovieTVStats = false;
                    ShowLoading = false;
                    ShowTranscriptStats = true;
                    break;
                default:
                    SectionLabel = string.Empty;
                    SortedCount = 0;
                    UnsortedCount = 0;
                    ErrorCount = 0;
                    WarningCount = 0;
                    MessageCount = 0;
                    ShowMovieTVStats = false;
                    ShowLoading = false;
                    ShowTranscriptStats = false;
                    break;
            }
        }
    }
}
