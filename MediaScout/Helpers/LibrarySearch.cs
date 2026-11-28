using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaScout.Helpers
{
    /// <summary>The rule the search box above a list uses to decide whether a title stays in view.</summary>
    public static class LibrarySearch
    {
        /// <summary>
        /// A title matches when the text is found in its name or in the name of one of its genres (ignoring case), or in its year. An empty text
        /// matches everything.
        /// </summary>
        public static bool Matches(string? name, string? year, IEnumerable<string?>? genreNames, string text) =>
            name!.LastIndexOf(text, StringComparison.CurrentCultureIgnoreCase) != -1
            || (year != null && year.LastIndexOf(text) != -1)
            || (genreNames?.Any(genre => genre?.Contains(text, StringComparison.CurrentCultureIgnoreCase) == true) ?? false);
    }
}
