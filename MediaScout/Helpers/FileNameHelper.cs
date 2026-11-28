using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    public static partial class FileNameHelper
    {
        /// <summary>
        /// Reads the season and episode number out of a file name. The naming styles are tried from the most explicit to
        /// the loosest and the first one that matches decides. A full parse needs both numbers; a name that only carries
        /// an episode number returns false but still reports that number, which callers use.
        /// </summary>
        public static bool TryParseTVFileName(string fileName, out int seasonID, out int episodeID) =>
            TryParseTVFileName(fileName, out seasonID, out episodeID, out _);

        /// <summary>As above, and also says where the season and episode numbers end in the name (0 when none were found).</summary>
        public static bool TryParseTVFileName(string fileName, out int seasonID, out int episodeID, out int numbersEnd)
        {
            foreach (Regex style in NamingStyles)
            {
                Match match = style.Match(fileName);
                if (!match.Success)
                {
                    continue;
                }

                episodeID = int.Parse(match.Groups["ep"].Value);
                seasonID = match.Groups["se"].Success ? int.Parse(match.Groups["se"].Value) : -1;
                numbersEnd = match.Index + match.Length;
                return seasonID >= 0;
            }

            seasonID = -1;
            episodeID = -1;
            numbersEnd = 0;
            return false;
        }

        /// <summary>
        /// The episodes a file holds when its name gives more than one: "S01E01E02" and "1x01x02" list them, "S01E01-E03",
        /// "S01E01-S01E03", "s01e01-03" and "1x01-1x03" give a range (Kodi, Plex, Jellyfin and Emby all read a hyphen as "to").
        /// Only episodes of the same season count, and the first must be <paramref name="firstEpisode"/> of <paramref name="season"/>
        /// as <see cref="TryParseTVFileName(string, out int, out int)"/> read it. A name with one episode gives just that one.
        /// </summary>
        public static IReadOnlyList<int> EpisodeNumbers(string fileName, int season, int firstEpisode)
        {
            foreach (Regex style in (Regex[])[MultiSeasonEpisodeRegex(), MultiCrossEpisodeRegex()])
            {
                Match match = style.Match(fileName);
                if (!match.Success
                    || int.Parse(match.Groups["se"].Value) != season
                    || int.Parse(match.Groups["first"].Value) != firstEpisode)
                {
                    continue;
                }

                List<int> episodes = [firstEpisode];
                foreach (Match part in MultiPartRegex().Matches(match.Groups["rest"].Value))
                {
                    if (part.Groups["season"].Success && int.Parse(part.Groups["season"].Value) != season)
                    {
                        return [firstEpisode]; // a run into another season is not followed
                    }

                    int number = int.Parse(part.Groups["ep"].Value);
                    int previous = episodes[^1];
                    if (part.Groups["dash"].Success)
                    {
                        // "to": every episode up to this one. A range that runs backwards or very far is not a range.
                        if (number <= previous || number - previous > 30)
                        {
                            return [firstEpisode];
                        }

                        episodes.AddRange(Enumerable.Range(previous + 1, number - previous));
                    }
                    else if (number != previous)
                    {
                        episodes.Add(number);
                    }
                }

                return [.. episodes.Distinct().Order()];
            }

            return [firstEpisode];
        }

        // "S01E01E02", "S01E01-E03", "S01E01-S01E03", "s01e01 - s01e03", "s01e01-03". After a spaced hyphen the season must be repeated
        // (so a title like "E3 Conference" is not a range), and a bare number must touch the hyphen and not run on into a word ("S01E01-720p").
        [GeneratedRegex(@"(?<![A-Za-z0-9])S(?<se>[0-9]{1,4})[ ._]?E(?<first>[0-9]{1,3})(?<rest>(?:\s*-\s*S[0-9]{1,4}[ ._]?E[0-9]{1,3}|-E[0-9]{1,3}|[ ._]?E[0-9]{1,3}|-[0-9]{1,3}(?![0-9A-Za-z]))+)", RegexOptions.IgnoreCase)]
        private static partial Regex MultiSeasonEpisodeRegex();

        // "1x01x02", "1x01-1x03", "1x01 - 1x03", "1x01-03". After a spaced hyphen the season must be repeated, so a title that starts
        // with a number ("1x01 - 24 Hours") is not read as a range.
        [GeneratedRegex(@"(?<![A-Za-z0-9])(?<se>[0-9]{1,4})x(?<first>[0-9]{1,3})(?<rest>(?:x[0-9]{1,3}|\s*-\s*[0-9]{1,4}x[0-9]{1,3}|-[0-9]{1,3}(?![0-9A-Za-z]))+)", RegexOptions.IgnoreCase)]
        private static partial Regex MultiCrossEpisodeRegex();

        // One further episode in the rest of a multi-episode match: an optional hyphen ("to"), an optional season, then the number.
        [GeneratedRegex(@"(?<dash>-)?\s*(?:S(?<season>[0-9]{1,4})[ ._]?E|(?<season>[0-9]{1,4})x|E|x)?(?<ep>[0-9]{1,3})", RegexOptions.IgnoreCase)]
        private static partial Regex MultiPartRegex();

        /// <summary>
        /// True when the name gives a season and episode explicitly ("S01E02", "1x02", "S01.EP02"), as opposed to a run of digits
        /// that only might be one ("Show 2011.11.15" is a date, not season 20, episode 11).
        /// </summary>
        public static bool HasExplicitSeasonEpisode(string fileName) =>
            SeasonDotEpisodeRegex().IsMatch(fileName) || SeasonEpisodeRegex().IsMatch(fileName);

        /// <summary>
        /// The air date in a daily show's file name, as yyyy-mm-dd: "2011-11-15", "2011.11.15", "2011 11 15", or day first
        /// ("15-11-2011"), as Kodi, Plex and Emby document. Only a real calendar date counts.
        /// </summary>
        public static bool TryParseAirDate(string fileName, out string airDate)
        {
            foreach (Regex style in (Regex[])[YearFirstDateRegex(), DayFirstDateRegex()])
            {
                Match match = style.Match(fileName);
                if (match.Success
                    && DateTime.TryParseExact($"{match.Groups["y"].Value}-{match.Groups["m"].Value}-{match.Groups["d"].Value}", "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime date))
                {
                    airDate = date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                    return true;
                }
            }

            airDate = string.Empty;
            return false;
        }

        /// <summary>
        /// An episode number given with an explicit marker but no season ("E05", "ep05", "Episode 5"), which Kodi documents for
        /// single-season shows. The season then comes from the folder the file is in.
        /// </summary>
        public static bool TryParseEpisodeOnly(string fileName, out int episodeID)
        {
            Match match = EpisodeOnlyRegex().Match(Path.GetFileNameWithoutExtension(fileName));
            episodeID = match.Success ? int.Parse(match.Groups["ep"].Value) : -1;
            return match.Success;
        }

        [GeneratedRegex(@"(?<![0-9])(?<y>(?:19|20)[0-9]{2})[-. ](?<m>[0-9]{2})[-. ](?<d>[0-9]{2})(?![0-9])")]
        private static partial Regex YearFirstDateRegex();

        [GeneratedRegex(@"(?<![0-9])(?<d>[0-9]{2})[-. ](?<m>[0-9]{2})[-. ](?<y>(?:19|20)[0-9]{2})(?![0-9])")]
        private static partial Regex DayFirstDateRegex();

        [GeneratedRegex(@"(?<![A-Za-z0-9])(?:episode|ep|e)[ ._-]?(?<ep>[0-9]{1,3})(?![0-9])", RegexOptions.IgnoreCase)]
        private static partial Regex EpisodeOnlyRegex();

        private static readonly Regex[] NamingStyles =
        [
            SeasonDotEpisodeRegex(),
            SeasonEpisodeRegex(),
            LeadingSeasonEpisodeRegex(),
            LeadingEpisodeRegex(),
            EmbeddedSeasonEpisodeRegex(),
        ];

        // "S01.EP02" (any single character between the season and EP).
        [GeneratedRegex("S(?<se>[0-9]{1,4}).EP(?<ep>[0-9]{1,3})", RegexOptions.IgnoreCase)]
        private static partial Regex SeasonDotEpisodeRegex();

        // "S01E02", "1x02", and "01E02" (a season without the S, which a custom file name format can produce).
        [GeneratedRegex("S(?<se>[0-9]{1,4})E(?<ep>[0-9]{1,3})|(?<se>[0-9]{1,4})x(?<ep>[0-9]{1,3})|(?<![A-Za-z0-9])(?<se>[0-9]{1,4})E(?<ep>[0-9]{1,3})(?![0-9])", RegexOptions.IgnoreCase)]
        private static partial Regex SeasonEpisodeRegex();

        // A name that starts with season and episode run together: "105" or "0105".
        [GeneratedRegex("^(?<se>[0-9]{1,2})(?<ep>[0-9]{2})", RegexOptions.IgnoreCase)]
        private static partial Regex LeadingSeasonEpisodeRegex();

        // A name that starts with only a two digit episode number.
        [GeneratedRegex("^(?<ep>[0-9]{2})", RegexOptions.IgnoreCase)]
        private static partial Regex LeadingEpisodeRegex();

        // Season and episode run together anywhere in the name: "Title 214".
        [GeneratedRegex("(?<se>[0-9]{1,2})(?<ep>[0-9]{2})", RegexOptions.IgnoreCase)]
        private static partial Regex EmbeddedSeasonEpisodeRegex();
    }
}
