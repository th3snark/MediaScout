namespace MediaScout.Helpers
{
    // The single place a naming format becomes a folder or file name. TVScout, MovieScout, the
    // Settings example labels and the Naming Overrides preview all call this, so a preview can never
    // disagree with what a real rename produces. Callers build the positional args themselves
    // (they own the data); this only applies the format and the shared cleansing pipeline.
    public static class NamingFormatter
    {
        // Folder names (show, season, specials, movie): drops empty bracket groups left by a blank
        // token, a bracketed year that repeats one already present, and dangling separators. For a season
        // or Specials folder, isSeasonFolder also counts a bare year (the season number) as the earlier one.
        public static string FormatFolderName(string format, object?[] args, string? replaceChar, bool isSeasonFolder = false)
        {
            string name = string.Format(format, args);
            name = FileSystemHelper.RemoveEmptyBracketGroups(name);
            name = FileSystemHelper.RemoveDuplicateYears(name, countBareYears: isSeasonFolder);
            name = FileSystemHelper.TrimTrailingSeparators(name);
            return FileSystemHelper.MakeSafePathComponent(FileSystemHelper.GetValidName(name, replaceChar), trimEnd: true);
        }

        // An episode file that holds several episodes is named with the range, in the style the format already uses, so the players
        // read every episode in it: "{1}x{3}" becomes "{1}x{3}-{1}x{N}" (01x01-01x02, as Kodi documents), "E{3}" becomes "E{3}-E{N}"
        // (S01E01-E02, as Kodi, Plex, Jellyfin and Emby document), and anything else gets "{3}-{N}". {N} is a new last argument
        // holding the last episode's number; {2}, the episode name, becomes the names of all of them. Returns the format and args
        // to pass to FormatFileName.
        public static (string Format, object?[] Args) WithEpisodeRange(string format, object?[] args, string lastEpisodeNumber, string combinedEpisodeName)
        {
            object?[] expanded = [.. args, lastEpisodeNumber];
            expanded[2] = combinedEpisodeName;
            string last = "{" + args.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}";

            int season = format.IndexOf("{1}", System.StringComparison.Ordinal);
            int episode = format.IndexOf("{3}", System.StringComparison.Ordinal);
            if (episode < 0)
            {
                return (format, expanded);
            }

            string between = season >= 0 && season < episode ? format[(season + 3)..episode] : string.Empty;
            string range = between.Equals("x", System.StringComparison.OrdinalIgnoreCase)
                ? "{1}" + between + "{3}-{1}" + between + last
                : between.Length > 0 && char.ToUpperInvariant(between[^1]) == 'E'
                    ? "{3}-" + between[^1] + last
                    : "{3}-" + last;

            int start = range.StartsWith("{1}", System.StringComparison.Ordinal) ? season : episode;
            return (format[..start] + range + format[(episode + 3)..], expanded);
        }

        // File names (episode, movie), without the extension. Deliberately does not remove empty
        // bracket groups or trim separators, matching the long-standing file behaviour.
        public static string FormatFileName(string format, object?[] args, string? replaceChar)
        {
            string name = string.Format(format, args);
            name = FileSystemHelper.RemoveDuplicateYears(name);
            return FileSystemHelper.MakeSafePathComponent(FileSystemHelper.GetValidName(name, replaceChar), trimEnd: false);
        }
    }
}
