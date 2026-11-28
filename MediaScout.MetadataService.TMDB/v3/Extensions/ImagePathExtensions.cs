using MediaScout.MetadataService.TMDB.v3.Model;

namespace MediaScout.MetadataService.TMDB.v3.Extensions
{
    internal static class ImagePathExtensions
    {
        private const string OriginalSize = "original";

        internal static string? CompleteImagePath(string? path, ImagesConfiguration configuration)
        {
            if (string.IsNullOrEmpty(path))
            {
                return path;
            }

            var baseUrl = configuration.SecureBaseUrl ?? configuration.BaseUrl;
            return baseUrl + OriginalSize + path;
        }

        internal static MovieSummary CompleteImagePaths(this MovieSummary movieSummary, ImagesConfiguration configuration)
        {
            movieSummary.BackdropPath = CompleteImagePath(movieSummary.BackdropPath, configuration);
            movieSummary.PosterPath = CompleteImagePath(movieSummary.PosterPath, configuration);
            return movieSummary;
        }

        internal static Movie CompleteImagePaths(this Movie movie, ImagesConfiguration configuration)
        {
            movie.BackdropPath = CompleteImagePath(movie.BackdropPath, configuration);
            movie.PosterPath = CompleteImagePath(movie.PosterPath, configuration);

            if (movie.BelongsToCollection != null)
            {
                movie.BelongsToCollection.PosterPath = CompleteImagePath(movie.BelongsToCollection.PosterPath, configuration);
                movie.BelongsToCollection.BackdropPath = CompleteImagePath(movie.BelongsToCollection.BackdropPath, configuration);
            }

            if (movie.ProductionCompanies != null)
            {
                foreach (var productionCompany in movie.ProductionCompanies)
                {
                    productionCompany.LogoPath = CompleteImagePath(productionCompany.LogoPath, configuration);
                }
            }

            return movie;
        }

        internal static TVShowSummary CompleteImagePaths(this TVShowSummary tvShowSummary, ImagesConfiguration configuration)
        {
            tvShowSummary.BackdropPath = CompleteImagePath(tvShowSummary.BackdropPath, configuration);
            tvShowSummary.PosterPath = CompleteImagePath(tvShowSummary.PosterPath, configuration);
            return tvShowSummary;
        }

        internal static Credits CompleteImagePaths(this Credits credits, ImagesConfiguration configuration)
        {
            if (credits.Cast != null)
            {
                foreach (var castMember in credits.Cast)
                {
                    castMember.ProfilePath = CompleteImagePath(castMember.ProfilePath, configuration);
                }
            }

            if (credits.Crew != null)
            {
                foreach (var crewMember in credits.Crew)
                {
                    crewMember.ProfilePath = CompleteImagePath(crewMember.ProfilePath, configuration);
                }
            }

            return credits;
        }

        internal static AggregateCredits CompleteImagePaths(this AggregateCredits credits, ImagesConfiguration configuration)
        {
            if (credits.Crew != null)
            {
                foreach (var crewMember in credits.Crew)
                {
                    crewMember.ProfilePath = CompleteImagePath(crewMember.ProfilePath, configuration);
                }
            }

            return credits;
        }

        internal static MovieImages CompleteImagePaths(this MovieImages movieImages, ImagesConfiguration configuration)
        {
            if (movieImages.Posters != null)
            {
                foreach (var poster in movieImages.Posters)
                {
                    poster.FilePath = CompleteImagePath(poster.FilePath, configuration);
                }
            }

            if (movieImages.Backdrops != null)
            {
                foreach (var backdrop in movieImages.Backdrops)
                {
                    backdrop.FilePath = CompleteImagePath(backdrop.FilePath, configuration);
                }
            }

            return movieImages;
        }

        internal static Person CompleteImagePaths(this Person person, ImagesConfiguration configuration)
        {
            person.ProfilePath = CompleteImagePath(person.ProfilePath, configuration);
            return person;
        }

        internal static PersonImages CompleteImagePaths(this PersonImages personImages, ImagesConfiguration configuration)
        {
            if (personImages.Profiles != null)
            {
                foreach (var profile in personImages.Profiles)
                {
                    profile.FilePath = CompleteImagePath(profile.FilePath, configuration);
                }
            }

            return personImages;
        }

        internal static TVShow CompleteImagePaths(this TVShow tvShow, ImagesConfiguration configuration)
        {
            tvShow.BackdropPath = CompleteImagePath(tvShow.BackdropPath, configuration);
            tvShow.PosterPath = CompleteImagePath(tvShow.PosterPath, configuration);

            if (tvShow.CreatedBy != null)
            {
                foreach (var person in tvShow.CreatedBy)
                {
                    person.ProfilePath = CompleteImagePath(person.ProfilePath, configuration);
                }
            }

            if (tvShow.LastEpisodeToAir != null)
            {
                tvShow.LastEpisodeToAir.StillPath = CompleteImagePath(tvShow.LastEpisodeToAir.StillPath, configuration);
            }

            if (tvShow.NextEpisodeToAir != null)
            {
                tvShow.NextEpisodeToAir.StillPath = CompleteImagePath(tvShow.NextEpisodeToAir.StillPath, configuration);
            }

            if (tvShow.Networks != null)
            {
                foreach (var network in tvShow.Networks)
                {
                    network.LogoPath = CompleteImagePath(network.LogoPath, configuration);
                }
            }

            if (tvShow.ProductionCompanies != null)
            {
                foreach (var productionCompany in tvShow.ProductionCompanies)
                {
                    productionCompany.LogoPath = CompleteImagePath(productionCompany.LogoPath, configuration);
                }
            }

            if (tvShow.Seasons != null)
            {
                foreach (var season in tvShow.Seasons)
                {
                    season.PosterPath = CompleteImagePath(season.PosterPath, configuration);
                }
            }

            return tvShow;
        }
    }
}
