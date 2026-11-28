using System;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    public static partial class SearchTermHelper
    {
        public static string? GetSearchTerm(string? searchTerm)
        {
            if (string.IsNullOrEmpty(searchTerm))
            {
                return searchTerm;
            }

            string original = searchTerm;
            try
            {
                // A Plex edition tag ("{edition-Final Cut}") says which cut of the film this is, not what to search for.
                searchTerm = EditionTagRegex().Replace(searchTerm, " ");

                // So does a site's ID tag ("{tmdb-603}", "[tvdbid-81189]"): it names the match, it is not part of the title.
                searchTerm = ProviderIdTags.Strip(searchTerm);

                //Apply the search term filters regex pattern replacing each match with a single space
                string pattern = Properties.Settings.Default.SearchTermFilters;
                searchTerm = Regex.Replace(searchTerm, pattern, " ", RegexOptions.IgnoreCase);

                //Replace multiple spaces with a single space
                searchTerm = WhitespaceRunRegex().Replace(searchTerm, " ");

                //Trim any spaces off the ends of the search terms
                searchTerm = searchTerm.Trim();
            }
            catch (Exception ex)
            {
                AppMessageBox.Show(ex.Message, MessageCaptions.Error);
            }

            // A title that is only a number ("1923", "2012") is wiped out by the four-digit filter, which exists to strip a year
            // from a longer name. Never hand back nothing: keep the name, minus brackets and separators, or as it was.
            return string.IsNullOrWhiteSpace(searchTerm) ? KeepTheName(original) : searchTerm;
        }

        private static string KeepTheName(string name)
        {
            string cleaned = BracketedGroupRegex().Replace(name, " ");
            cleaned = SeparatorRegex().Replace(cleaned, " ");
            cleaned = WhitespaceRunRegex().Replace(cleaned, " ").Trim();
            return cleaned.Length > 0 ? cleaned : name.Trim();
        }

        [GeneratedRegex(@"\([^)]*\)|\[[^\]]*\]|\{[^}]*\}")]
        private static partial Regex BracketedGroupRegex();

        [GeneratedRegex(@"\{edition-[^{}]*\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EditionTagRegex();

        [GeneratedRegex(@"[._\-]")]
        private static partial Regex SeparatorRegex();

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhitespaceRunRegex();
    }
}
