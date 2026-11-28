using System;

namespace MediaScout.Helpers
{
    /// <summary>The web pages a title can be opened at, on the metadata services it was matched with.</summary>
    public static class LibraryLinks
    {
        /// <summary>
        /// The show's page on TheTVDB by its ID, routed through TheTVDB's dereferrer so it resolves without knowing the series' current
        /// slug; or, when it has no ID yet, a search for its name.
        /// </summary>
        public static string TvdbSeries(string? id, string? name) =>
            id != null
                ? $"https://www.thetvdb.com/dereferrer/series/{id}"
                : $"https://www.thetvdb.com/search?query={Uri.EscapeDataString(SearchPhrase(name))}";

        /// <summary>The movie's page on TMDb by its ID, or, when it has no ID yet, a search for its name.</summary>
        public static string TmdbMovie(string? id, string? name) =>
            id != null
                ? $"https://www.themoviedb.org/movie/{id}"
                : $"https://www.themoviedb.org/search?query={Uri.EscapeDataString(SearchPhrase(name))}";

        // The sites' own search does not understand a year as a word ("300 (2007) 2007" finds nothing, "300" does), so search by title only.
        private static string SearchPhrase(string? name) => SearchTitleMatch.StripTrailingYear(name);
    }
}
