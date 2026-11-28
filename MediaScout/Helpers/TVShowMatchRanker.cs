using System;
using System.Linq;
using MediaScout.Models.XML;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Title/alias comparison helpers used to rank TVDB search results against a search term.
    /// Widening the plain Title comparisons MainWindow used to do with these lets a series whose
    /// TVDB Aliases/translated names match the search term (e.g. "Bron/Broen" aliased as
    /// "The Bridge") rank alongside a literal title match, instead of only an unrelated
    /// identically-titled result (e.g. a remake) ever qualifying. Extracted out of MainWindow's
    /// code-behind so this logic is unit-testable without instantiating a WPF Window.
    /// </summary>
    public static class TVShowMatchRanker
    {
        public static bool TitleOrAliasEquals(TVShowXML tvShowXML, string searchTerm)
        {
            if (tvShowXML.Title == searchTerm)
            {
                return true;
            }

            return tvShowXML.Aliases?.Any(alias => string.Equals(alias, searchTerm, StringComparison.OrdinalIgnoreCase)) ?? false;
        }

        public static bool TitleOrAliasContains(TVShowXML tvShowXML, string searchTerm)
        {
            if (tvShowXML.Title != null && tvShowXML.Title.Contains(searchTerm))
            {
                return true;
            }

            return tvShowXML.Aliases?.Any(alias => alias.IndexOf(searchTerm, StringComparison.OrdinalIgnoreCase) >= 0) ?? false;
        }
    }
}
