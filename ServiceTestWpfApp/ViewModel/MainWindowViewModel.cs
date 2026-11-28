using System;

namespace ServiceTestWpfApp.ViewModel
{
    public class MainWindowViewModel
    {
        public TmdbMoviesTabViewModel TmdbMovies { get; }
        public TmdbTvShowsTabViewModel TmdbTvShows { get; }
        public TvdbSeriesTabViewModel TvdbSeries { get; }

        public MainWindowViewModel(
           TmdbMoviesTabViewModel tmdbMovies,
           TmdbTvShowsTabViewModel tmdbTvShows,
           TvdbSeriesTabViewModel tvdbSeries)
        {
            TmdbMovies = tmdbMovies ?? throw new ArgumentNullException(nameof(tmdbMovies));
            TmdbTvShows = tmdbTvShows ?? throw new ArgumentNullException(nameof(tmdbTvShows));
            TvdbSeries = tvdbSeries ?? throw new ArgumentNullException(nameof(tvdbSeries));
        }
    }
}
