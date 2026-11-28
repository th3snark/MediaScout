using MediaScout.MetadataService.TMDB.v3.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MediaScout.MetadataService.TMDB.v3.Extensions
{
    public static class JsonElementExtensions
    {
        // TMDB's catalog can contain sparse stubs whose JSON omits fields entirely rather than
        // nulling them (confirmed live: searching "Backrooms" returns "The Backrooms Collection",
        // id 1769838, missing genre_ids/popularity/release_date/video/vote_average/vote_count) -
        // every mapper below reads through these helpers instead of bare GetProperty so one such
        // entry degrades to defaults instead of throwing KeyNotFoundException ("The given key was
        // not present in the dictionary.") and failing the whole call.
        #region Safe Property Access Helpers

        private static string? GetStringOrDefault(this JsonElement e, string propertyName) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;

        private static int GetInt32OrDefault(this JsonElement e, string propertyName, int defaultValue = 0) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetInt32() : defaultValue;

        private static int? GetNullableInt32(this JsonElement e, string propertyName) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetInt32() : null;

        private static long GetInt64OrDefault(this JsonElement e, string propertyName, long defaultValue = 0) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetInt64() : defaultValue;

        private static float GetSingleOrDefault(this JsonElement e, string propertyName, float defaultValue = 0f) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetSingle() : defaultValue;

        private static double GetDoubleOrDefault(this JsonElement e, string propertyName, double defaultValue = 0d) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDouble() : defaultValue;

        private static bool GetBooleanOrDefault(this JsonElement e, string propertyName, bool defaultValue = false) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetBoolean() : defaultValue;

        // Treats an empty string the same as a missing/null date - matches TMDB's habit of sending
        // "" for an unknown release/air date rather than omitting or nulling the field.
        private static DateTime? GetDateTimeOrDefault(this JsonElement e, string propertyName) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind != JsonValueKind.Null && v.GetString() != String.Empty
                ? v.GetDateTime()
                : null;

        private static IEnumerable<JsonElement> GetArrayOrEmpty(this JsonElement e, string propertyName) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind == JsonValueKind.Array
                ? v.EnumerateArray()
                : Enumerable.Empty<JsonElement>();

        // For a nested object (e.g. "images", "belongs_to_collection") - returns a default JsonElement
        // (ValueKind.Undefined) when missing/null, which every helper above already treats as absent.
        private static JsonElement GetObjectOrDefault(this JsonElement e, string propertyName) =>
            e.TryGetProperty(propertyName, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;

        #endregion

        public static MovieSummary ToMovieSummaryModel(this JsonElement ms)
        {
            return new MovieSummary
            {
                Adult = ms.GetBooleanOrDefault("adult"),
                BackdropPath = ms.GetStringOrDefault("backdrop_path"),
                GenreIds = (from g in ms.GetArrayOrEmpty("genre_ids") select g.GetInt32()).ToList(),
                Id = ms.GetInt32OrDefault("id"),
                OriginalLanguage = ms.GetStringOrDefault("original_language"),
                OriginalTitle = ms.GetStringOrDefault("original_title"),
                Overview = ms.GetStringOrDefault("overview"),
                Popularity = ms.GetSingleOrDefault("popularity"),
                PosterPath = ms.GetStringOrDefault("poster_path"),
                ReleaseDate = ms.GetDateTimeOrDefault("release_date"),
                Title = ms.GetStringOrDefault("title"),
                Video = ms.GetBooleanOrDefault("video"),
                VoteAverage = ms.GetSingleOrDefault("vote_average"),
                VoteCount = ms.GetInt32OrDefault("vote_count"),
            };
        }

        public static TVShowSummary ToTVShowSummaryModel(this JsonElement tvss)
        {
            return new TVShowSummary
            {
                BackdropPath = tvss.GetStringOrDefault("backdrop_path"),
                FirstAirDate = tvss.GetDateTimeOrDefault("first_air_date"),
                GenreIds = (from g in tvss.GetArrayOrEmpty("genre_ids") select g.GetInt32()).ToList(),
                Id = tvss.GetInt32OrDefault("id"),
                Name = tvss.GetStringOrDefault("name"),
                OriginCountry = (from c in tvss.GetArrayOrEmpty("origin_country") select c.GetString()).ToList(),
                OriginalLanguage = tvss.GetStringOrDefault("original_language"),
                OriginalName = tvss.GetStringOrDefault("original_name"),
                Overview = tvss.GetStringOrDefault("overview"),
                Popularity = tvss.GetSingleOrDefault("popularity"),
                PosterPath = tvss.GetStringOrDefault("poster_path"),
                VoteAverage = tvss.GetSingleOrDefault("vote_average"),
                VoteCount = tvss.GetInt32OrDefault("vote_count"),
            };
        }

        public static Movie ToMovieModel(this JsonElement m)
        {
            JsonElement btc = m.GetObjectOrDefault("belongs_to_collection");
            JsonElement altTitles = m.GetObjectOrDefault("alternative_titles");

            return new Movie
            {
                Adult = m.GetBooleanOrDefault("adult"),
                AlternativeTitles = altTitles.ValueKind == JsonValueKind.Object
                    ? (from t in altTitles.GetArrayOrEmpty("titles")
                       select new AlternativeTitle
                       {
                           ISO_3166_1 = t.GetStringOrDefault("iso_3166_1"),
                           Title = t.GetStringOrDefault("title"),
                       }).ToList()
                    : [],
                BackdropPath = m.GetStringOrDefault("backdrop_path"),
                BelongsToCollection = btc.ValueKind == JsonValueKind.Object ? new MovieCollection
                {
                    Id = btc.GetInt32OrDefault("id"),
                    Name = btc.GetStringOrDefault("name"),
                    PosterPath = btc.GetStringOrDefault("poster_path"),
                    BackdropPath = btc.GetStringOrDefault("backdrop_path"),
                } : null,
                Budget = m.GetInt32OrDefault("budget"),
                HomePage = m.GetStringOrDefault("homepage"),
                Genres = (from g in m.GetArrayOrEmpty("genres")
                          select new MovieGenre
                          {
                              Id = g.GetInt32OrDefault("id"),
                              Name = g.GetStringOrDefault("name"),
                          }).ToList(),
                Id = m.GetInt32OrDefault("id"),
                ImdbId = m.GetStringOrDefault("imdb_id"),
                OriginalLanguage = m.GetStringOrDefault("original_language"),
                OriginalTitle = m.GetStringOrDefault("original_title"),
                Overview = m.GetStringOrDefault("overview"),
                Popularity = m.GetSingleOrDefault("popularity"),
                PosterPath = m.GetStringOrDefault("poster_path"),
                ProductionCompanies = (from c in m.GetArrayOrEmpty("production_companies")
                                       select new ProductionCompany
                                       {
                                           Id = c.GetInt32OrDefault("id"),
                                           LogoPath = c.GetStringOrDefault("logo_path"),
                                           Name = c.GetStringOrDefault("name"),
                                           OriginCountry = c.GetStringOrDefault("origin_country"),
                                       }).ToList(),
                ProductionCountries = (from c in m.GetArrayOrEmpty("production_countries")
                                       select new ProductionCountry
                                       {
                                           ISO_3166_1 = c.GetStringOrDefault("iso_3166_1"),
                                           Name = c.GetStringOrDefault("name"),
                                       }).ToList(),
                ReleaseDate = m.GetDateTimeOrDefault("release_date"),
                Revenue = m.GetInt64OrDefault("revenue"),
                Runtime = m.GetNullableInt32("runtime"),
                SpokenLanguages = (from l in m.GetArrayOrEmpty("spoken_languages")
                                   select new Language
                                   {
                                       ISO_639_1 = l.GetStringOrDefault("iso_639_1"),
                                       Name = l.GetStringOrDefault("name"),
                                   }).ToList(),
                Status = m.GetStringOrDefault("status"),
                Tagline = m.GetStringOrDefault("tagline"),
                Title = m.GetStringOrDefault("title"),
                Video = m.GetBooleanOrDefault("video"),
                VoteAverage = m.GetSingleOrDefault("vote_average"),
                VoteCount = m.GetInt32OrDefault("vote_count"),
            };
        }

        public static Credits ToCreditsModel(this JsonElement cr)
        {
            return new Credits
            {
                Id = cr.GetInt32OrDefault("id"),
                Cast = (from c in cr.GetArrayOrEmpty("cast")
                        select new CastMember
                        {
                            Id = c.GetInt32OrDefault("id"),
                            Name = c.GetStringOrDefault("name"),
                            Character = c.GetStringOrDefault("character"),
                            Order = c.GetInt32OrDefault("order"),
                            ProfilePath = c.GetStringOrDefault("profile_path"),
                        }).ToList(),
                Crew = (from c in cr.GetArrayOrEmpty("crew")
                        select new CrewMember
                        {
                            Id = c.GetInt32OrDefault("id"),
                            Name = c.GetStringOrDefault("name"),
                            Department = c.GetStringOrDefault("department"),
                            Job = c.GetStringOrDefault("job"),
                            ProfilePath = c.GetStringOrDefault("profile_path"),
                        }).ToList(),
            };
        }

        public static AggregateCredits ToAggregateCreditsModel(this JsonElement cr)
        {
            return new AggregateCredits
            {
                Id = cr.GetInt32OrDefault("id"),
                Crew = (from c in cr.GetArrayOrEmpty("crew")
                        select new AggregateCrewMember
                        {
                            Id = c.GetInt32OrDefault("id"),
                            Name = c.GetStringOrDefault("name"),
                            Department = c.GetStringOrDefault("department"),
                            ProfilePath = c.GetStringOrDefault("profile_path"),
                            Jobs = (from j in c.GetArrayOrEmpty("jobs")
                                    select new AggregateCrewJob
                                    {
                                        Job = j.GetStringOrDefault("job"),
                                        EpisodeCount = j.GetInt32OrDefault("episode_count"),
                                    }).ToList(),
                        }).ToList(),
            };
        }

        public static MovieImages ToMovieImagesModel(this JsonElement mi)
        {
            return new MovieImages
            {
                Id = mi.GetInt32OrDefault("id"),
                Backdrops = (from i in mi.GetArrayOrEmpty("backdrops")
                             select i.ToMovieImageModel()).ToList(),
                Posters = (from i in mi.GetArrayOrEmpty("posters")
                           select i.ToMovieImageModel()).ToList(),
            };
        }

        private static MovieImage ToMovieImageModel(this JsonElement i)
        {
            return new MovieImage
            {
                FilePath = i.GetStringOrDefault("file_path"),
                Width = i.GetInt32OrDefault("width"),
                Height = i.GetInt32OrDefault("height"),
                Iso639_1 = i.GetStringOrDefault("iso_639_1"),
                VoteAverage = i.GetDoubleOrDefault("vote_average"),
                VoteCount = i.GetInt32OrDefault("vote_count"),
            };
        }

        public static Person ToPersonModel(this JsonElement p)
        {
            return new Person
            {
                Id = p.GetInt32OrDefault("id"),
                Name = p.GetStringOrDefault("name"),
                Gender = p.GetNullableInt32("gender"),
                ProfilePath = p.GetStringOrDefault("profile_path"),
            };
        }

        public static PersonImages ToPersonImagesModel(this JsonElement pi)
        {
            return new PersonImages
            {
                Id = pi.GetInt32OrDefault("id"),
                Profiles = (from i in pi.GetArrayOrEmpty("profiles")
                            select new PersonImage
                            {
                                FilePath = i.GetStringOrDefault("file_path"),
                                Width = i.GetInt32OrDefault("width"),
                                Height = i.GetInt32OrDefault("height"),
                            }).ToList(),
            };
        }

        public static ImagesConfiguration ToImagesConfigurationModel(this JsonElement c)
        {
            JsonElement images = c.GetObjectOrDefault("images");

            return new ImagesConfiguration
            {
                BaseUrl = images.GetStringOrDefault("base_url"),
                SecureBaseUrl = images.GetStringOrDefault("secure_base_url"),
            };
        }

        public static TVShow ToTVShowModel(this JsonElement tvs)
        {
            return new TVShow
            {
                BackdropPath = tvs.GetStringOrDefault("backdrop_path"),
                CreatedBy = (from p in tvs.GetArrayOrEmpty("created_by")
                             select new Person
                             {
                                 Id = p.GetInt32OrDefault("id"),
                                 CreditId = p.GetStringOrDefault("credit_id"),
                                 Name = p.GetStringOrDefault("name"),
                                 Gender = p.GetNullableInt32("gender"),
                                 ProfilePath = p.GetStringOrDefault("profile_path"),
                             }).ToList(),
                EpisodeRunTime = (from ert in tvs.GetArrayOrEmpty("episode_run_time")
                                  select ert.GetInt32()).ToList(),
                FirstAirDate = tvs.GetDateTimeOrDefault("first_air_date"),
                Genres = (from g in tvs.GetArrayOrEmpty("genres")
                          select new TVShowGenre
                          {
                              Id = g.GetInt32OrDefault("id"),
                              Name = g.GetStringOrDefault("name"),
                          }).ToList(),
                HomePage = tvs.GetStringOrDefault("homepage"),
                Id = tvs.GetInt32OrDefault("id"),
                InProduction = tvs.GetBooleanOrDefault("in_production"),
                Languages = (from l in tvs.GetArrayOrEmpty("languages") select l.GetString()).ToList(),
                LastAirDate = tvs.GetDateTimeOrDefault("last_air_date"),
                LastEpisodeToAir = tvs.ToTVShowEpisodeModelOrDefault("last_episode_to_air"),
                Name = tvs.GetStringOrDefault("name"),
                NextEpisodeToAir = tvs.ToTVShowEpisodeModelOrDefault("next_episode_to_air"),
                Networks = (from n in tvs.GetArrayOrEmpty("networks")
                            select new Network
                            {
                                Id = n.GetInt32OrDefault("id"),
                                LogoPath = n.GetStringOrDefault("logo_path"),
                                Name = n.GetStringOrDefault("name"),
                                OriginCountry = n.GetStringOrDefault("origin_country"),
                            }).ToList(),
                NumberOfEpisodes = tvs.GetNullableInt32("number_of_episodes"),
                NumberOfSeasons = tvs.GetInt32OrDefault("number_of_seasons"),
                OriginCountry = (from oc in tvs.GetArrayOrEmpty("origin_country") select oc.GetString()).ToList(),
                OriginalLanguage = tvs.GetStringOrDefault("original_language"),
                OriginalName = tvs.GetStringOrDefault("original_name"),
                Overview = tvs.GetStringOrDefault("overview"),
                Popularity = tvs.GetSingleOrDefault("popularity"),
                PosterPath = tvs.GetStringOrDefault("poster_path"),
                ProductionCompanies = (from c in tvs.GetArrayOrEmpty("production_companies")
                                       select new ProductionCompany
                                       {
                                           Id = c.GetInt32OrDefault("id"),
                                           LogoPath = c.GetStringOrDefault("logo_path"),
                                           Name = c.GetStringOrDefault("name"),
                                           OriginCountry = c.GetStringOrDefault("origin_country"),
                                       }).ToList(),
                Seasons = (from s in tvs.GetArrayOrEmpty("seasons")
                           select new TVShowSeason
                           {
                               AirDate = s.GetDateTimeOrDefault("air_date"),
                               EpisodeCount = s.GetInt32OrDefault("episode_count"),
                               Id = s.GetInt32OrDefault("id"),
                               Name = s.GetStringOrDefault("name"),
                               Overview = s.GetStringOrDefault("overview"),
                               PosterPath = s.GetStringOrDefault("poster_path"),
                               SeasonNumber = s.GetInt32OrDefault("season_number"),
                           }).ToList(),
                Status = tvs.GetStringOrDefault("status"),
                Type = tvs.GetStringOrDefault("type"),
                VoteAverage = tvs.GetSingleOrDefault("vote_average"),
                VoteCount = tvs.GetInt32OrDefault("vote_count"),
            };
        }

        private static TVShowEpisode? ToTVShowEpisodeModelOrDefault(this JsonElement tvs, string propertyName)
        {
            JsonElement e = tvs.GetObjectOrDefault(propertyName);
            if (e.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new TVShowEpisode
            {
                AirDate = e.GetDateTimeOrDefault("air_date"),
                EpisodeNumber = e.GetInt32OrDefault("episode_number"),
                Id = e.GetInt32OrDefault("id"),
                Name = e.GetStringOrDefault("name"),
                Overview = e.GetStringOrDefault("overview"),
                ProductionCode = e.GetStringOrDefault("production_code"),
                SeasonNumber = e.GetInt32OrDefault("season_number"),
                ShowId = e.GetInt32OrDefault("show_id"),
                StillPath = e.GetStringOrDefault("still_path"),
                VoteAverage = e.GetSingleOrDefault("vote_average"),
                VoteCount = e.GetInt32OrDefault("vote_count"),
            };
        }
    }
}
