using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Shell;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.TMDB.v3;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Looks up a TMDB match for every movie in the list (one search each, with progress that can be paused or stopped) and lets
    /// the user adjust each match, or mark it Skip, before Process All starts. Closing the window stops any lookup still running.
    /// </summary>
    public sealed partial class ProcessAllMoviesViewModel : DialogViewModel
    {
        private readonly ObservableCollection<Movie> _movies;
        private readonly string _language;
        private readonly ITMDBMetadataService _tmdbService;
        private readonly AsyncOperation _loading = new("Loading");

        public ProcessAllMoviesViewModel(ObservableCollection<Movie> movies, string language, ITMDBMetadataService tmdbService, Dispatcher dispatcher)
        {
            _movies = movies;
            _language = language;
            _tmdbService = tmdbService;
            MaxValue = movies.Count;

            MovieSearchList = [];
            DisplayList = new DispatchingCollection<ObservableCollection<MoviesSearch>, MoviesSearch>(MovieSearchList, dispatcher);
        }

        /// <summary>The matches found so far, in the order the movies were given.</summary>
        public ObservableCollection<MoviesSearch> MovieSearchList { get; }

        /// <summary>What the grid shows: <see cref="MovieSearchList"/>, with changes marshalled onto the window's thread.</summary>
        public DispatchingCollection<ObservableCollection<MoviesSearch>, MoviesSearch> DisplayList { get; }

        public int CurrentValue { get; private set; }

        public int MaxValue { get; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanProcess))]
        [NotifyPropertyChangedFor(nameof(CanStop))]
        [NotifyPropertyChangedFor(nameof(ResultsEnabled))]
        public partial bool IsLoading { get; set; } = true;

        [ObservableProperty]
        public partial bool IsPaused { get; set; }

        [ObservableProperty]
        public partial string LoadingText { get; set; } = "Loading";

        [ObservableProperty]
        public partial TaskbarItemProgressState ProgressState { get; set; } = TaskbarItemProgressState.Normal;

        [ObservableProperty]
        public partial double ProgressValue { get; set; }

        /// <summary>Process is offered once loading has finished (or been stopped) and there is something to process.</summary>
        public bool CanProcess => !IsLoading && MovieSearchList.Count > 0;

        public bool CanStop => IsLoading;

        public bool ResultsEnabled => !IsLoading;

        public async Task LoadAsync()
        {
            try
            {
                foreach (Movie movie in _movies)
                {
                    _loading.Cts.Token.ThrowIfCancellationRequested();
                    await _loading.WaitIfPausedAsync();

                    if (!movie.IsUnsortedFileCollection)
                    {
                        int? year = int.TryParse(movie.GetYear(), out int parsedYear) ? parsedYear : null;
                        var page = await _tmdbService.SearchMovieAsync(movie.GetSearchTerm()!, year, _language, cancellationToken: _loading.Cts.Token);
                        MovieSearchList.Add(new MoviesSearch(movie, page.ToMovieXmlArray()));
                    }

                    CurrentValue++;
                    UpdateProgress();
                }

                LoadingCompleted();
            }
            catch (OperationCanceledException) when (_loading.IsCancellationRequested)
            {
                // Stopped by the user (or the window closed): Stop has already put the dialog into its finished state.
            }
        }

        private void UpdateProgress()
        {
            LoadingText = "Loading (" + CurrentValue + "/" + MaxValue + ")";
            ProgressValue = MaxValue == 0 ? 0 : (double)CurrentValue / MaxValue;
        }

        private void LoadingCompleted()
        {
            IsLoading = false;
            OnPropertyChanged(nameof(CanProcess));
        }

        /// <summary>Searches again for one movie with a term the user typed, replacing that row's choices.</summary>
        public async Task SearchAsync(MoviesSearch row, string term)
        {
            int? year = int.TryParse(row.Movie.Year, out int parsedYear) ? parsedYear : null;
            var page = await _tmdbService.SearchMovieAsync(term, year, _language);
            row.SearchResults = page.ToMovieXmlArray();
        }

        /// <summary>Stops any lookup still running; what has been found so far is kept.</summary>
        [RelayCommand]
        public void Stop()
        {
            _loading.Cts.Cancel();
            _loading.PauseGate.Set();
            if (IsLoading)
            {
                LoadingCompleted();
            }
        }

        [RelayCommand]
        public void TogglePause()
        {
            if (!IsLoading)
            {
                return;
            }

            IsPaused = !IsPaused;
            if (IsPaused)
            {
                _loading.PauseGate.Reset();
                ProgressState = TaskbarItemProgressState.Paused;
            }
            else
            {
                _loading.PauseGate.Set();
                ProgressState = TaskbarItemProgressState.Normal;
            }
        }

        [RelayCommand]
        private void Process() => Close(true);
    }
}
