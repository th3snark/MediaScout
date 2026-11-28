using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace MediaScout.Models.NFO
{
    /// <summary>
    /// Keeps the newer Kodi tags (&lt;uniqueid&gt;, &lt;ratings&gt;) in step with the older plain ones MediaScout has always written (&lt;id&gt;,
    /// &lt;rating&gt;). The two are written together, and the older ones are what the app's own editor changes, so an .nfo is brought
    /// into line when it is saved: an edited rating or ID never leaves a stale value in the newer tag for Plex or Kodi to read.
    /// </summary>
    public static class NfoTagSync
    {
        /// <summary>
        /// <paramref name="ids"/> with the ID of <paramref name="type"/> set to <paramref name="value"/> (or removed when the value is
        /// empty). The entry becomes the default one unless another already is. Null when nothing is left.
        /// </summary>
        public static List<UniqueIdNFO>? WithUniqueId(List<UniqueIdNFO>? ids, string type, string? value, bool makeDefault)
        {
            List<UniqueIdNFO> list = ids ?? [];
            UniqueIdNFO? existing = list.FirstOrDefault(id => string.Equals(id.Type, type, StringComparison.OrdinalIgnoreCase));

            if (string.IsNullOrWhiteSpace(value))
            {
                if (existing != null)
                {
                    list.Remove(existing);
                }

                return list.Count == 0 ? null : list;
            }

            if (existing == null)
            {
                existing = new UniqueIdNFO { Type = type };
                list.Add(existing);
            }

            existing.Value = value.Trim();
            if (makeDefault && !list.Any(id => id != existing && IsTrue(id.Default)))
            {
                existing.Default = "true";
            }

            return list;
        }

        /// <summary>
        /// <paramref name="ratings"/> with the rating called <paramref name="name"/> set to the plain rating text
        /// <paramref name="plainRating"/> (and its vote count when given). A rating that is missing, unreadable or not above zero
        /// leaves the list as it was.
        /// </summary>
        public static List<RatingNFO>? WithRating(List<RatingNFO>? ratings, string name, string? plainRating, string? votes = null)
        {
            string? value = NormalizeRating(plainRating);
            if (value == null)
            {
                return ratings is { Count: > 0 } ? ratings : null; // never an empty list, which would write an empty <ratings />
            }

            List<RatingNFO> list = ratings ?? [];
            RatingNFO? existing = list.FirstOrDefault(rating => string.Equals(rating.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new RatingNFO { Name = name, Max = "10" };
                list.Add(existing);
            }

            existing.Value = value;
            if (!string.IsNullOrWhiteSpace(votes))
            {
                existing.Votes = votes.Trim();
            }

            if (!list.Any(rating => IsTrue(rating.Default)))
            {
                existing.Default = "true";
            }

            return list;
        }

        /// <summary>A rating as plain invariant text ("8.2"), or null when it is empty, unreadable or not above zero.</summary>
        public static string? NormalizeRating(string? rating)
        {
            if (string.IsNullOrWhiteSpace(rating))
            {
                return null;
            }

            // The editor writes the plain rating in the user's culture ("8,2"), the fetch in invariant text ("8.2"): try invariant first.
            bool parsed = decimal.TryParse(rating, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)
                || decimal.TryParse(rating, NumberStyles.Float, CultureInfo.CurrentCulture, out number);
            return parsed && number > 0 ? number.ToString(CultureInfo.InvariantCulture) : null;
        }

        private static bool IsTrue(string? value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }
}
