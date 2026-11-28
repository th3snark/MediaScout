using System;
using System.Collections.Generic;
using System.Linq;

namespace MediaScout.Models.NFO
{
    /// <summary>
    /// The several values of a genre, studio, director or writer field. Kodi, Plex's NFO agent, Jellyfin and Emby read one tag per
    /// value (&lt;genre&gt;Action&lt;/genre&gt;&lt;genre&gt;Drama&lt;/genre&gt;), so that is how they are written. The rest of the app
    /// works with its own delimited text ("|Action||Drama|"), which <see cref="ToDelimited"/> and <see cref="FromDelimited"/> give and
    /// take. A tag read from an older file that holds that text, or Kodi's "Action / Drama", is split into its values.
    /// </summary>
    public static class NfoValueList
    {
        /// <summary>The values as the app's delimited text ("|Action||Drama|"), or null when there are none.</summary>
        public static string? ToDelimited(IEnumerable<string?> tags)
        {
            List<string> values = Normalize(tags);
            return values.Count == 0 ? null : "|" + string.Join("||", values) + "|";
        }

        /// <summary>The values in the app's delimited text, or in Kodi's " / " form; one plain value is taken as it is.</summary>
        public static List<string> FromDelimited(string? text) => Normalize([text]);

        /// <summary>Each value once, trimmed, with any delimited text split into its values.</summary>
        public static List<string> Normalize(IEnumerable<string?> tags) =>
            [.. tags.SelectMany(Split).Distinct(StringComparer.OrdinalIgnoreCase)];

        private static IEnumerable<string> Split(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return [];
            }

            string[] parts = text.Contains('|')
                ? text.Split('|')
                : text.Split(" / ");
            return parts.Select(part => part.Trim()).Where(part => part.Length > 0);
        }
    }
}
