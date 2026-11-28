using MediaScout.Enums;
using MediaScout.GUITypes;

namespace MediaScout.Messages
{
    // Published by TVShowListViewModel/MovieListViewModel's Change/Remove image commands and by
    // IImagePickerService so MainWindow's WPF-bound "Managed Image Display Routines"
    // (UpdateTVPoster/UpdateSeasonPoster/UpdateEpisodePoster/UpdateMoviePoster/UpdateMovieFilePoster)
    // can refresh the on-screen Image controls without those commands/service holding a MainWindow
    // reference. See the Phase 10 (Images) migration plan history.
    public sealed record TVShowImageChangedMessage(TVShow TVShow, TVShowPosterType PosterType);

    public sealed record SeasonImageChangedMessage(Season Season, TVShowPosterType PosterType);

    public sealed record EpisodePosterImageChangedMessage(Episode Episode, string? FileName);

    public sealed record MovieImageChangedMessage(Movie Movie, MoviePosterType PosterType);

    public sealed record MovieFileImageChangedMessage(MovieFile MovieFile, MoviePosterType PosterType);
}
