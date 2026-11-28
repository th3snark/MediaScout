using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Recognises the files of one movie or episode that is split over several video files. Kodi, Plex, Jellyfin and Emby all stack
    /// "Name - cd1", "Name - disc2", "Name.part3", "Name_pt1" (a number, or a to d, after cd, dvd, disc, disk, part or pt) into
    /// one item, so a rename must keep that token or the stack falls apart.
    /// </summary>
    /// <remarks>
    /// A name that merely ends in "Part 2" is often a real title ("...Deathly Hallows - Part 2"). So a token that the title of the
    /// movie or episode itself ends with is not taken for a split, unless a sibling video in the same folder is the same name with a
    /// different token, which is what a real stack looks like.
    /// </remarks>
    public static partial class SplitFileNames
    {
        // The token at the very end of a name, after a separator or bracket (never inside a word): cd1, Part 2, pt.3, disc-a.
        [GeneratedRegex(@"(?<![A-Za-z0-9])(?<token>(?<kind>cd|dvd|disc|disk|part|pt)[ ._-]?(?<number>[0-9]{1,2}|[a-d]))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex TrailingPartRegex();

        [GeneratedRegex(@"[\s._-]+")]
        private static partial Regex SeparatorRunRegex();

        /// <summary>
        /// The split-part token at the end of <paramref name="file"/>'s name, as it is written there ("part1", "Pt 2"), or null when the
        /// file is not one part of several. <paramref name="itemTitle"/> is the title of the movie or episode, so a title that ends in
        /// "Part 2" is not mistaken for a token.
        /// </summary>
        public static string? FindSplitToken(FileInfo file, IEnumerable<string>? allowedFileTypes, string? itemTitle)
        {
            string baseName = Path.GetFileNameWithoutExtension(file.Name);
            Match own = TrailingPartRegex().Match(baseName);
            if (!own.Success)
            {
                return null;
            }

            return TitleEndsWithToken(itemTitle, own) && !HasSiblingPart(file, baseName, allowedFileTypes) ? null : own.Groups["token"].Value;
        }

        /// <summary>
        /// The token at the end of <paramref name="baseName"/> (a name without its extension) when one of
        /// <paramref name="siblingBaseNames"/> is the same name with a different token. Otherwise null.
        /// </summary>
        public static string? FindStackToken(string baseName, IEnumerable<string> siblingBaseNames)
        {
            Match own = TrailingPartRegex().Match(baseName);
            if (!own.Success)
            {
                return null;
            }

            string key = Key(baseName, own);
            string number = own.Groups["number"].Value;
            foreach (string sibling in siblingBaseNames)
            {
                Match other = TrailingPartRegex().Match(sibling);
                if (other.Success
                    && Key(sibling, other) == key
                    && !string.Equals(other.Groups["number"].Value, number, StringComparison.OrdinalIgnoreCase))
                {
                    return own.Groups["token"].Value;
                }
            }

            return null;
        }

        /// <summary>The name without a split-part token at its end ("Heat - Final Cut - cd1" gives "Heat - Final Cut"); unchanged when there is none.</summary>
        public static string WithoutTrailingToken(string baseName)
        {
            Match own = TrailingPartRegex().Match(baseName);
            return own.Success ? baseName[..own.Index].TrimEnd(' ', '.', '_', '-') : baseName;
        }

        // True when the title itself ends in the same token ("...Deathly Hallows: Part 2" and a file "... - Part 2").
        private static bool TitleEndsWithToken(string? title, Match token)
        {
            Match inTitle = string.IsNullOrWhiteSpace(title) ? Match.Empty : TrailingPartRegex().Match(title.Trim());
            return inTitle.Success
                && string.Equals(inTitle.Groups["kind"].Value, token.Groups["kind"].Value, StringComparison.OrdinalIgnoreCase)
                && string.Equals(inTitle.Groups["number"].Value, token.Groups["number"].Value, StringComparison.OrdinalIgnoreCase);
        }

        // Whether another allowed video in the file's folder is the same name with a different token. Nothing is read from disk
        // unless the name ends in something that looks like a token.
        private static bool HasSiblingPart(FileInfo file, string baseName, IEnumerable<string>? allowedFileTypes)
        {
            try
            {
                List<string> siblings = [.. (file.Directory?.EnumerateFiles() ?? [])
                    .Where(other => !string.Equals(other.FullName, file.FullName, StringComparison.OrdinalIgnoreCase) && AllowedFileTypes.Contains(allowedFileTypes, other.Extension))
                    .Select(other => Path.GetFileNameWithoutExtension(other.Name))];
                return FindStackToken(baseName, siblings) != null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        // What the two parts have in common: the name before the token, with its separators evened out.
        private static string Key(string baseName, Match match) =>
            SeparatorRunRegex().Replace(baseName[..match.Index], " ").Trim().ToUpperInvariant();
    }
}
