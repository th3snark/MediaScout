using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using MediaScout.Models.XML;

namespace MediaScout.Helpers
{
    public static class ListHelper
    {
        public static string BuildStringFromGenreEnumerable(IEnumerable<GenreXML>? genreEnumerable)
        {
            if (genreEnumerable?.Any() == true)
            {
                var str = String.Join("||", from genre in genreEnumerable
                                            select genre.Name);
                return $"|{str}|";

            }
            return String.Empty;
        }

        public static List<GenreXML> BuildGenreListFromGenreEnumerable(IEnumerable<GenreXML>? genreEnumerable)
        {
            if (genreEnumerable?.Any() == true)
            {
                return (from genre in genreEnumerable
                        select new GenreXML
                        {
                            Name = genre.Name,
                        }).ToList();
            }
            return [];
        }

        public static Collection<GenreXML> BuildGenreArrayFromString(string? genreDelimitedString)
        {
            if (!String.IsNullOrEmpty(genreDelimitedString))
            {
                var delimiter = new char[] { DetermineDelimiter(genreDelimitedString) };

                var genreNames = genreDelimitedString.Split(delimiter, StringSplitOptions.RemoveEmptyEntries);

                return [with(
                   (from genreName in genreNames
                    select new GenreXML
                    {
                        Name = genreName.Trim(),
                    }).ToList())];
            }
            return [];
        }

        public static Collection<StudioXML> BuildStudioArrayFromString(string? studioDelimitedString)
        {
            if (!String.IsNullOrEmpty(studioDelimitedString))
            {
                var delimiter = new char[] { DetermineDelimiter(studioDelimitedString) };

                var studioNames = studioDelimitedString.Split(delimiter, StringSplitOptions.RemoveEmptyEntries);

                return [with(
                   (from studioName in studioNames
                    select new StudioXML
                    {
                        Name = studioName.Trim(),
                    }).ToList())];
            }
            return [];
        }

        public static string BuildStringFromStudioEnumerable(IEnumerable<StudioXML>? studioEnumerable)
        {
            if (studioEnumerable?.Any() == true)
            {
                var str = String.Join("||", from studio in studioEnumerable
                                            select studio.Name);
                return $"|{str}|";

            }
            return String.Empty;
        }

        public static List<StudioXML> BuildStudioListFromStudioEnumerable(IEnumerable<StudioXML>? studioEnumerable)
        {
            if (studioEnumerable?.Any() == true)
            {
                return (from studio in studioEnumerable
                        select new StudioXML
                        {
                            Name = studio.Name,
                        }).ToList();
            }
            return [];
        }

        public static string BuildStringFromPersonEnumerable(IEnumerable<PersonXML>? personEnumerable, string role)
        {
            if (personEnumerable?.Any() == true)
            {
                var str = String.Join("||", from person in personEnumerable
                                            where person.Type == "Crew" && person.Role == role
                                            select person.Name);
                return $"|{str}|";
            }
            return String.Empty;
        }

        // TMDB crew credits can list the same physical person multiple times, once per job they
        // held (e.g. a costume designer credited as both "Costume Supervisor" and "Key Costumer") -
        // deliberate, since ToCrewPersonList/BuildStringFromPersonEnumerable need one row per job to
        // match every Director/Writer credit for the NFO. Display and thumbnail-download call sites
        // don't want that fan-out (same name/thumb repeated, and colliding on the same destination
        // filename) - this collapses back to one entry per person for those, keyed by ID where
        // present (TVDB/TMDB's own person id) falling back to Name, scoped per Type so a same-named
        // Actor and Crew entry never merge.
        public static IEnumerable<PersonXML> DistinctByPerson(IEnumerable<PersonXML>? personEnumerable)
        {
            if (personEnumerable == null)
            {
                return Enumerable.Empty<PersonXML>();
            }

            return personEnumerable
                .GroupBy(p => (p.Type, Key: string.IsNullOrEmpty(p.ID) ? p.Name : p.ID))
                .Select(g => g.First());
        }

        // Label for the "Saving <label> Thumb..."/"No <label> Found" transcript messages in
        // MovieScout/TVScout - reflects which of Cast/Crew is actually enabled instead of always
        // saying "Actors", which was misleading once Crew downloads existed alongside Cast.
        public static string BuildPersonTypesLabel(bool includeCast, bool includeCrew)
        {
            if (includeCast && includeCrew)
            {
                return "Cast/Crew";
            }

            return includeCrew ? "Crew" : "Cast";
        }

        public static string BuildStringFromCastEnumerable(IEnumerable<PersonXML>? personEnumerable)
        {
            if (personEnumerable?.Any() == true)
            {
                var str = String.Join("||", from person in personEnumerable
                                            where person.Type == "Actor" || person.Type == "Guest"
                                            select person.Name);
                return $"|{str}|";
            }
            return String.Empty;
        }

        // '|' is this app's own delimiter (BuildStringFromGenreEnumerable/BuildStringFromStudioEnumerable).
        // '/' and ',' are accepted as fallbacks since some metadata sources (e.g. TVDB) have historically
        // been joined with those instead, producing a single un-split item otherwise.
        private static char DetermineDelimiter(string delimitedString)
        {
            if (delimitedString.IndexOf('|') >= 0)
            {
                return '|';
            }

            if (delimitedString.IndexOf('/') >= 0)
            {
                return '/';
            }

            return ',';
        }
    }
}
