using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.Helpers;
using MediaScout.Models.XML;

namespace MediaScout.MetadataMapping
{
    /// <summary>
    /// Maps MediaScout.MetadataService.TMDB's raw TMDB API DTOs onto the existing
    /// MovieXML/PersonXML/PosterXML models (MediaScout.Models.XML) so the
    /// existing NFO-writing extensions (MovieXMLExtensions.SaveNFO, etc.) keep working unchanged.
    /// </summary>
    public static class TmdbMappingExtensions
    {
        // Maps languages.xml's language abbreviations to a representative TMDB release-country
        // code, used only to prioritize TMDB's per-country alternative-title list toward the
        // user's configured language when populating MovieXML.AlternativeTitles below.
        private static readonly Dictionary<string, string> LanguageToCountry = new(StringComparer.OrdinalIgnoreCase)
        {
            ["da"] = "DK",
            ["fi"] = "FI",
            ["nl"] = "NL",
            ["de"] = "DE",
            ["it"] = "IT",
            ["es"] = "ES",
            ["fr"] = "FR",
            ["pl"] = "PL",
            ["hu"] = "HU",
            ["el"] = "GR",
            ["tr"] = "TR",
            ["ru"] = "RU",
            ["he"] = "IL",
            ["ja"] = "JP",
            ["pt"] = "PT",
            ["zh"] = "CN",
            ["cs"] = "CZ",
            ["en"] = "US",
            ["sv"] = "SE",
            ["no"] = "NO",
        };

        public static MovieXML ToMovieXml(this Movie movie, Credits? credits = null)
        {
            MovieXML movieXML = new()
            {
                ID = movie.Id.ToString(CultureInfo.InvariantCulture),
                OriginalTitle = !string.IsNullOrWhiteSpace(movie.Title) ? movie.Title : movie.OriginalTitle,
                Overview = movie.Overview,
                IMDBID = movie.ImdbId,
                HomePage = movie.HomePage,
                RunTime = movie.Runtime?.ToString(CultureInfo.InvariantCulture),
                Rating = movie.VoteAverage.ToString(CultureInfo.InvariantCulture),
                RatingCount = movie.VoteCount.ToString(CultureInfo.InvariantCulture),
                Status = movie.Status,
                Budget = movie.Budget.ToString(CultureInfo.InvariantCulture),
                Revenue = movie.Revenue.ToString(CultureInfo.InvariantCulture),
                Adult = movie.Adult.ToString(CultureInfo.InvariantCulture),
                Popularity = movie.Popularity.ToString(CultureInfo.InvariantCulture),
                PosterPath = movie.PosterPath,
                BackdropPath = movie.BackdropPath,
            };

            if (movie.ReleaseDate.HasValue)
            {
                movieXML.ReleaseDate = movie.ReleaseDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                movieXML.Year = movie.ReleaseDate.Value.Year.ToString(CultureInfo.InvariantCulture);
            }

            if (!string.IsNullOrEmpty(movie.Tagline))
            {
                movieXML.TagLines.Add(movie.Tagline);
            }

            if (movie.Genres != null)
            {
                foreach (var genre in movie.Genres)
                {
                    movieXML.Genres.Add(new GenreXML { Name = genre.Name });
                }
            }

            if (movie.ProductionCompanies != null)
            {
                foreach (var productionCompany in movie.ProductionCompanies)
                {
                    movieXML.Studios.Add(new StudioXML { Name = productionCompany.Name });
                }
            }

            if (credits != null)
            {
                movieXML.Persons.AddRange(credits.ToPersonList());
            }

            if (movie.AlternativeTitles != null)
            {
                string? preferredCountry = LanguageToCountry.TryGetValue(LanguageHelper.GetLanguageAbbreviation(), out string? country) ? country : null;

                movieXML.AlternativeTitles = movie.AlternativeTitles
                    .Where(t => !string.IsNullOrWhiteSpace(t.Title) && !string.Equals(t.Title, movieXML.OriginalTitle, StringComparison.OrdinalIgnoreCase))
                    .GroupBy(t => t.Title, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .OrderByDescending(t => preferredCountry != null && string.Equals(t.ISO_3166_1, preferredCountry, StringComparison.OrdinalIgnoreCase))
                    .Select(t => $"{t.Title} ({t.ISO_3166_1})")
                    .ToList();
            }

            return movieXML;
        }

        public static MovieXML[] ToMovieXmlArray(this Page<MovieSummary> page)
        {
            return page.Results.Select(movieSummary =>
            {
                MovieXML movieXML = new()
                {
                    ID = movieSummary.Id.ToString(CultureInfo.InvariantCulture),
                    OriginalTitle = !string.IsNullOrWhiteSpace(movieSummary.Title) ? movieSummary.Title : movieSummary.OriginalTitle,
                    Overview = movieSummary.Overview,
                    PosterThumb = movieSummary.PosterPath,
                };

                if (movieSummary.ReleaseDate.HasValue)
                {
                    movieXML.ReleaseDate = movieSummary.ReleaseDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    movieXML.Year = movieSummary.ReleaseDate.Value.Year.ToString(CultureInfo.InvariantCulture);
                }

                return movieXML;
            }).ToArray();
        }

        public static MovieXML[] ToMovieXmlArray(this Movie movie)
        {
            if (movie == null)
            {
                return Array.Empty<MovieXML>();
            }

            MovieXML movieXML = new()
            {
                ID = movie.Id.ToString(CultureInfo.InvariantCulture),
                OriginalTitle = !string.IsNullOrWhiteSpace(movie.Title) ? movie.Title : movie.OriginalTitle,
                Overview = movie.Overview,
                PosterThumb = movie.PosterPath,
            };

            if (movie.ReleaseDate.HasValue)
            {
                movieXML.ReleaseDate = movie.ReleaseDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                movieXML.Year = movie.ReleaseDate.Value.Year.ToString(CultureInfo.InvariantCulture);
            }

            return new[] { movieXML };
        }

        public static List<PersonXML> ToPersonList(this Credits credits)
        {
            List<PersonXML> personList = [];

            if (credits.Cast != null)
            {
                foreach (var castMember in credits.Cast)
                {
                    personList.Add(new PersonXML
                    {
                        ID = castMember.Id.ToString(CultureInfo.InvariantCulture),
                        Name = castMember.Name,
                        Type = "Actor",
                        Role = castMember.Character?.Trim(),
                        Thumb = castMember.ProfilePath,
                    });
                }
            }

            if (credits.Crew != null)
            {
                foreach (var crewMember in credits.Crew)
                {
                    personList.Add(new PersonXML
                    {
                        ID = crewMember.Id.ToString(CultureInfo.InvariantCulture),
                        Name = crewMember.Name,
                        Type = "Crew",
                        Role = crewMember.Job?.Trim(),
                        Thumb = crewMember.ProfilePath,
                    });
                }
            }

            return personList;
        }

        // TMDB's aggregate_credits groups crew by person, with a Jobs list (one person can hold
        // several jobs across a show's run, e.g. "Writer" and "Story Editor"). Flattened to one
        // PersonXML per (person, job) - same shape movie credits already use (one row per credit) -
        // so ListHelper.BuildStringFromPersonEnumerable's exact Role == "Director"/"Writer" match
        // picks up every matching job without needing a "primary job" heuristic.
        public static List<PersonXML> ToCrewPersonList(this AggregateCredits credits)
        {
            List<PersonXML> personList = [];

            if (credits?.Crew != null)
            {
                foreach (var crewMember in credits.Crew)
                {
                    if (crewMember.Jobs == null)
                    {
                        continue;
                    }

                    foreach (var job in crewMember.Jobs)
                    {
                        personList.Add(new PersonXML
                        {
                            ID = crewMember.Id.ToString(CultureInfo.InvariantCulture),
                            Name = crewMember.Name,
                            Type = "Crew",
                            Role = job.Job?.Trim(),
                            Thumb = crewMember.ProfilePath,
                        });
                    }
                }
            }

            return personList;
        }

        public static PosterXML[]? ToPosterArray(this MovieImages movieImages, bool backdrop, string? preferredLanguage = null)
        {
            var images = backdrop ? movieImages.Backdrops : movieImages.Posters;
            if (images == null)
            {
                return null;
            }

            var posterList = images
               .OrderByDescending(image => ArtworkLanguageRanker.LanguageRank(image.Iso639_1, preferredLanguage))
               .ThenByDescending(image => image.VoteAverage)
               .Select(image => new PosterXML
               {
                   PosterUri = image.FilePath,
                   ThumbUri = image.FilePath,
                   Resolution = $"{image.Width}x{image.Height}",
                   Language = image.Iso639_1,
                   Score = image.VoteAverage,
                   // TMDB has no equivalent of TVDB's Artwork.IncludesText flag, so this stays
                   // default (false) for TMDB-sourced posters.
               }).ToArray();

            return posterList;
        }

        public static List<PosterXML> ToPersonImageList(this PersonImages personImages)
        {
            List<PosterXML> posterList = [];

            if (personImages.Profiles != null)
            {
                foreach (var profile in personImages.Profiles)
                {
                    posterList.Add(new PosterXML
                    {
                        PosterUri = profile.FilePath,
                        ThumbUri = profile.FilePath,
                        Resolution = $"{profile.Width}x{profile.Height}",
                    });
                }
            }

            return posterList;
        }
    }
}
