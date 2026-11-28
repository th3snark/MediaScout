using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Whether a search result is really called what was searched for. Used to tell a search narrowed by a year that found the title
    /// from one that only returned look-alikes ("The Big Heat" for "Heat"), so a wrong year can't hide the right result.
    /// </summary>
    public static partial class SearchTitleMatch
    {
        [GeneratedRegex(@"\s*\(\d{4}\)\s*$")]
        private static partial Regex TrailingYear();

        /// <summary>True when the two names are the same ignoring case, surrounding space and a trailing "(1995)" - TVDB names a series "The Bridge (2011)" to tell it from another "The Bridge".</summary>
        public static bool IsNamed(string? candidate, string? term)
        {
            if (string.IsNullOrWhiteSpace(candidate) || string.IsNullOrWhiteSpace(term))
            {
                return false;
            }

            return string.Equals(Normalise(candidate), Normalise(term), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when the name already ends in a year in brackets, as TVDB's "The Bridge (2011)" does.</summary>
        public static bool HasTrailingYear(string? name) => !string.IsNullOrWhiteSpace(name) && TrailingYear().IsMatch(name.Trim());

        public static bool AnyIsNamed(IEnumerable<string?> candidates, string? term) => candidates.Any(c => IsNamed(c, term));

        /// <summary>The name without a trailing "(1995)", so "300 (2007)" becomes "300".</summary>
        public static string StripTrailingYear(string? name) => name == null ? string.Empty : TrailingYear().Replace(name.Trim(), string.Empty);

        private static string Normalise(string name) => StripTrailingYear(name);
    }
}
