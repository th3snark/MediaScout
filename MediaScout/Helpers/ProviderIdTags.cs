using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>A metadata site's ID written into a folder or file name: the site ("tmdb", "imdb", "tvdb") and the ID itself.</summary>
    public sealed record ProviderId(string Source, string Value);

    /// <summary>
    /// The ID tags that Kodi, Plex, Jellyfin and Emby read in folder and file names to force a match: "{tmdb-603}", "[tmdbid-603]",
    /// "{imdb-tt0133093}", "[tvdbid=81189]", in curly or square brackets, with "-" or "=" and with or without "id".
    /// </summary>
    public static partial class ProviderIdTags
    {
        [GeneratedRegex(@"[\[{]\s*(?<source>tmdb|imdb|tvdb)(?:id)?\s*[-=]\s*(?<value>tt[0-9]+|[0-9]+)\s*[\]}]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TagRegex();

        /// <summary>Every ID tag in the names given, first name first, without repeats. IMDb IDs must start with "tt"; the others are numbers.</summary>
        public static IReadOnlyList<ProviderId> Find(params string?[] names)
        {
            List<ProviderId> found = [];
            foreach (string name in names.Where(name => !string.IsNullOrEmpty(name))!)
            {
                foreach (Match tag in TagRegex().Matches(name))
                {
                    string source = tag.Groups["source"].Value.ToLowerInvariant();
                    string value = tag.Groups["value"].Value.ToLowerInvariant();
                    if ((source == "imdb") != value.StartsWith("tt", StringComparison.Ordinal))
                    {
                        continue; // an IMDb ID is "tt..." and nothing else is
                    }

                    ProviderId id = new(source, value);
                    if (!found.Contains(id))
                    {
                        found.Add(id);
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// The two tag forms a naming format can insert for an ID, so a rename keeps it: "{tmdb-603}" (Kodi, Plex, Emby) and
        /// "[tmdbid-603]" (Jellyfin, Emby). Both are empty when there is no ID.
        /// </summary>
        public static (string Curly, string Square) TagsFor(string source, string? id) =>
            string.IsNullOrWhiteSpace(id) ? (string.Empty, string.Empty) : ("{" + source + "-" + id.Trim() + "}", "[" + source + "id-" + id.Trim() + "]");

        /// <summary>The name with its ID tags taken out (for a search term: the tag names the match, it is not part of the title).</summary>
        public static string Strip(string name) => TagRegex().Replace(name, " ");
    }
}
