using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Finds the version or edition label a user has already put in a movie or episode name, so a rename can keep it. Two cuts of one
    /// film in one folder are told apart by Jellyfin and Emby with " - label" after the folder's name ("Blade Runner (1982) - Final Cut.mkv"),
    /// by Plex with "{edition-Final Cut}"; renaming both files to the same new name would lose the label and leave "Name" and "Name #2".
    /// </summary>
    /// <remarks>
    /// This only ever keeps what is there. A label is recognised in the two shapes the players document, never guessed from release
    /// tags, so "Heat.1995.1080p.BluRay.x264-GRP.mkv" is still cleaned up as before.
    /// </remarks>
    public static partial class VersionLabels
    {
        // Plex: "Blade Runner (1982) {edition-Director's Cut}", on the folder, the file or both.
        [GeneratedRegex(@"\{edition-[^{}]+\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex EditionTagRegex();

        /// <summary>The Plex edition tag in a name ("{edition-Final Cut}"), or null.</summary>
        public static string? FindEditionTag(string name) =>
            EditionTagRegex().Match(name) is { Success: true } tag ? tag.Value : null;

        /// <summary>
        /// The label to add to the new name of a movie file, with the separator it goes after (" {edition-X}" or " - Label"), or null.
        /// <paramref name="baseName"/> is the file's name without its extension and without any split-part token. A name
        /// <paramref name="knownNames"/> contains (the folder's name, the title, the name the format gives) followed by " - " and some
        /// text carries that text as its label.
        /// </summary>
        public static string? FindMovieFileLabel(string baseName, IEnumerable<string?> knownNames)
        {
            if (FindEditionTag(baseName) is { } edition)
            {
                return " " + edition;
            }

            List<string> known = [.. knownNames.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!.Trim()).OrderByDescending(name => name.Length)];
            if (known.Any(name => string.Equals(name, baseName, StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            foreach (string name in known)
            {
                if (baseName.Length > name.Length + 3 && baseName.StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase))
                {
                    string label = baseName[(name.Length + 3)..].Trim();
                    if (label.Length > 0)
                    {
                        return " - " + label;
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// The " - Label" to add to the new name of an episode file, or null. Only a file that shares its episode with another video in
        /// its folder can be a version of it; the label is what follows the name they have in common. With
        /// <paramref name="allowDifferingTails"/> two files whose names differ right after a shared "... - " each keep their own tail
        /// ("... - 1080p" and "... - 4K"); that must be worked out before any of them is renamed, as renaming changes what they share.
        /// </summary>
        public static string? ForEpisodeFile(FileInfo file, IEnumerable<string>? allowedFileTypes, bool allowDifferingTails)
        {
            if (!FileNameHelper.TryParseTVFileName(file.Name, out int season, out int episode, out int numbersEnd))
            {
                return null;
            }

            string baseName = SplitFileNames.WithoutTrailingToken(Path.GetFileNameWithoutExtension(file.Name));
            try
            {
                foreach (FileInfo other in file.Directory?.EnumerateFiles() ?? [])
                {
                    if (string.Equals(other.FullName, file.FullName, StringComparison.OrdinalIgnoreCase)
                        || !AllowedFileTypes.Contains(allowedFileTypes, other.Extension)
                        || ExtraFileNames.IsEpisodeExtra(other.Name)
                        || !FileNameHelper.TryParseTVFileName(other.Name, out int otherSeason, out int otherEpisode)
                        || otherSeason != season || otherEpisode != episode)
                    {
                        continue;
                    }

                    string otherName = SplitFileNames.WithoutTrailingToken(Path.GetFileNameWithoutExtension(other.Name));
                    if (TailAfterSharedName(baseName, otherName, numbersEnd, allowDifferingTails) is { } label)
                    {
                        return " - " + label;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return null;
            }

            return null;
        }

        private static string? TailAfterSharedName(string name, string other, int numbersEnd, bool allowDifferingTails)
        {
            int shared = 0;
            while (shared < name.Length && shared < other.Length && char.ToUpperInvariant(name[shared]) == char.ToUpperInvariant(other[shared]))
            {
                shared++;
            }

            if (shared == name.Length)
            {
                return null; // this is the plain name (or the other's prefix), so it carries no label
            }

            string rest = name[shared..];
            string? label = null;
            if (shared == other.Length && rest.StartsWith(" - ", StringComparison.Ordinal))
            {
                label = rest[3..]; // the other is exactly the name they share and this one adds " - label" to it
            }
            else if (allowDifferingTails && shared >= numbersEnd && shared >= 3 && name[..shared].EndsWith(" - ", StringComparison.Ordinal))
            {
                label = rest; // both continue after a shared " - ", past the episode number
            }

            label = label?.Trim();
            return string.IsNullOrEmpty(label) ? null : label;
        }
    }
}
