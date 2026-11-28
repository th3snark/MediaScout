using System;
using MediaScout.GUITypes;

namespace MediaScout.Helpers
{
    // The sample values the Naming Overrides dialog previews a format against, taken from the title
    // that is already loaded in the list. Every Preview* method goes through NamingFormatter with the
    // same positional args the scouts build, so what is shown is what a rename would produce - except
    // where a value is not loaded in the UI and a sample stands in (see YearsApproximate).
    public class NamingPreviewSample
    {
        public string Title { get; init; } = string.Empty;
        public string? Year { get; init; }

        // The title's ID at TMDB (movies) or TheTVDB (shows), for the ID tag placeholders.
        public string? Id { get; init; }

        // Season sample: the show's first real season, with the years of its loaded episodes when known.
        public int SeasonNumber { get; init; } = 1;
        public string? SeasonStartYear { get; init; }
        public string? SeasonEndYear { get; init; }
        public string? SeasonName { get; init; }

        // Specials sample: years are the min/max across all special episodes, which are rarely loaded.
        public string? SpecialsStartYear { get; init; }
        public string? SpecialsEndYear { get; init; }

        public string EpisodeName { get; init; } = "Episode Name";
        public int EpisodeNumber { get; init; } = 1;

        // True when a year shown in the preview is a stand-in rather than read from loaded data.
        public bool YearsApproximate { get; init; }

        public string? CurrentFolderName { get; init; }

        // The settings the previews depend on, passed in so this stays testable without Settings.Default.
        public int SeasonNumZeroPadding { get; init; } = 2;
        public int SeasonFolderNumZeroPadding { get; init; } = 2;
        public int EpisodeNumZeroPadding { get; init; } = 2;
        public string? ReplaceChar { get; init; } = "-";

        // What the Seasons list uses to recognise season and Specials folders when it loads a show
        // (TVShow.LoadSeasons): the Season keyword list, the Specials keyword list and the global Special Format.
        public string? SeasonKeywords { get; init; } = "Season|Seasons";
        public string? SpecialsKeywords { get; init; } = "Special|Specials";
        public string? GlobalSpecialFormat { get; init; } = "Specials";

        public string PreviewTvFolder(string format) =>
            NamingFormatter.FormatFolderName(format, new object?[] { Title, Year, ProviderIdTags.TagsFor("tvdb", Id).Curly, ProviderIdTags.TagsFor("tvdb", Id).Square }, ReplaceChar);

        public string PreviewSeason(string format) =>
            NamingFormatter.FormatFolderName(format, SeasonArgs(SeasonNumber, SeasonStartYear, SeasonEndYear, SeasonName), ReplaceChar, isSeasonFolder: true);

        public string PreviewSpecials(string format) =>
            NamingFormatter.FormatFolderName(format, SeasonArgs(0, SpecialsStartYear, SpecialsEndYear, null), ReplaceChar, isSeasonFolder: true);

        public string PreviewTvFile(string format) =>
            NamingFormatter.FormatFileName(format, new object?[]
            {
                Title,
                SeasonNumber.ToString().PadLeft(SeasonNumZeroPadding, '0'),
                EpisodeName,
                EpisodeNumber.ToString().PadLeft(EpisodeNumZeroPadding, '0'),
                "1080p",
                "H.264",
                StreamDetailsDisplayHelper.SanitizeForNaming("2.40:1"),
                "AAC",
                "5.1",
                Year
            }, ReplaceChar) + ".mkv";

        // A warning when folders named by this Season Format would be renamed correctly but not listed in the
        // Seasons list after a reload (the list finds a season folder by the Season keyword and its number, or
        // by the shape of the title's own Season Format, which needs a {1} for the number).
        // Null when fine, or when the format cannot be previewed (that is reported as "invalid" separately).
        public string? SeasonDetectionWarning(string format)
        {
            try
            {
                string preview = PreviewSeason(format);
                return FileSystemHelper.TryGetSeasonNumberByKeyword(preview, SeasonKeywords).HasValue
                    || FileSystemHelper.BuildSeasonFolderDetectionRegex(format, SeasonFolderNumZeroPadding)?.IsMatch(preview) == true
                    ? null
                    : "Season folders named like this will not be listed in the Seasons list after a reload: include the season number (\"{1}\"), for example \"Season {1}\".";
            }
            catch (FormatException)
            {
                return null;
            }
        }

        // Same, for the Specials folder: the list finds it by a Specials keyword or by the shape of the
        // global Special Format, not by this title's own format.
        public string? SpecialsDetectionWarning(string format)
        {
            try
            {
                return FileSystemHelper.IsSpecialsFolderName(PreviewSpecials(format), SpecialsKeywords, GlobalSpecialFormat, SeasonFolderNumZeroPadding)
                    ? null
                    : "The Specials folder named like this will not be listed after a reload: include a Specials keyword (see Settings) as a word of its own, or keep it shaped like the global Special Format.";
            }
            catch (FormatException)
            {
                return null;
            }
        }

        public string PreviewMovieFolder(string format) =>
            NamingFormatter.FormatFolderName(format, MovieArgs(), ReplaceChar);

        public string PreviewMovieFile(string format) =>
            NamingFormatter.FormatFileName(format, MovieArgs(), ReplaceChar) + ".mkv";

        private object?[] SeasonArgs(int seasonNumber, string? startYear, string? endYear, string? seasonName) => new object?[]
        {
            Title,
            seasonNumber.ToString().PadLeft(SeasonFolderNumZeroPadding, '0'),
            startYear,
            endYear,
            seasonName
        };

        private object?[] MovieArgs() => new object?[]
        {
            Title,
            Year,
            "1080p",
            "H.264",
            StreamDetailsDisplayHelper.SanitizeForNaming("2.40:1"),
            "AAC",
            "5.1",
            ProviderIdTags.TagsFor("tmdb", Id).Curly,
            ProviderIdTags.TagsFor("tmdb", Id).Square
        };

        // Wraps a preview call so a bad format (stray brace, index past the args) reads "invalid"
        // rather than throwing into the UI, matching the Settings example labels.
        public static string Safe(Func<string> preview)
        {
            try
            {
                string result = preview();
                return string.IsNullOrEmpty(result) ? "invalid" : result;
            }
            catch (FormatException)
            {
                return "invalid";
            }
        }

        public static NamingPreviewSample FromMovie(Movie movie) => new()
        {
            Title = movie.Name ?? movie.FolderName ?? string.Empty,
            Year = movie.Year,
            Id = movie.ID,
            CurrentFolderName = movie.FolderName,
            ReplaceChar = Properties.Settings.Default.FileNameReplaceChar
        };

        public static NamingPreviewSample FromTVShow(TVShow show)
        {
            string? year = !string.IsNullOrEmpty(show.FirstAired) && show.FirstAired.Length >= 4 ? show.FirstAired.Substring(0, 4) : show.Year;

            // First real (non-Specials) season that the list has loaded.
            Season? season = null;
            if (show.SeasonCollection != null)
            {
                foreach (Season candidate in show.SeasonCollection)
                {
                    if (candidate.GetNumber() > 0 && (season == null || candidate.GetNumber() < season.GetNumber()))
                    {
                        season = candidate;
                    }
                }
            }

            int seasonNumber = season?.GetNumber() ?? 1;
            (string? start, string? end) = season?.EpisodeCollection != null ? YearRange(season.EpisodeCollection) : (null, null);

            // A season numbered by year (Storyville) is its own best sample; otherwise fall back to the show's year.
            bool approximate = start == null;
            start ??= seasonNumber >= 1900 ? seasonNumber.ToString() : year;
            end ??= start;

            // Until an episode has metadata (an ID), its EpisodeName is its file name, extension and all, which the preview would
            // show with the extension twice ("Show.S01E01.mkv.mkv"); keep the sample name for it.
            string episodeName = "Episode Name";
            if (season?.EpisodeCollection is { Count: > 0 } episodes && !string.IsNullOrEmpty(episodes[0].ID) && !string.IsNullOrWhiteSpace(episodes[0].EpisodeName))
            {
                episodeName = episodes[0].EpisodeName!.Trim();
            }

            return new NamingPreviewSample
            {
                Title = show.Name ?? show.FolderName ?? string.Empty,
                Year = year,
                Id = show.ID,
                SeasonNumber = seasonNumber,
                SeasonStartYear = start,
                SeasonEndYear = end,
                SeasonName = season?.Title,
                SpecialsStartYear = year,
                SpecialsEndYear = year,
                EpisodeName = episodeName,
                YearsApproximate = approximate,
                CurrentFolderName = show.FolderName,
                SeasonNumZeroPadding = int.TryParse(Properties.Settings.Default.SeasonNumZeroPadding, out int seasonPad) ? seasonPad : 2,
                SeasonFolderNumZeroPadding = int.TryParse(Properties.Settings.Default.SeasonFolderNumZeroPadding, out int seasonFolderPad) ? seasonFolderPad : 2,
                EpisodeNumZeroPadding = int.TryParse(Properties.Settings.Default.EpisodeNumZeroPadding, out int episodePad) ? episodePad : 2,
                ReplaceChar = Properties.Settings.Default.FileNameReplaceChar,
                SeasonKeywords = Properties.Settings.Default.SeasonFolderName,
                SpecialsKeywords = Properties.Settings.Default.SpecialsFolderName,
                GlobalSpecialFormat = Properties.Settings.Default.SpecialNameFormat
            };
        }

        private static (string? Start, string? End) YearRange(System.Collections.Generic.IEnumerable<Episode> episodes)
        {
            int? min = null;
            int? max = null;
            foreach (Episode episode in episodes)
            {
                if (!string.IsNullOrEmpty(episode.AirDate) && episode.AirDate.Length >= 4 && int.TryParse(episode.AirDate.AsSpan(0, 4), out int y))
                {
                    min = min == null ? y : Math.Min(min.Value, y);
                    max = max == null ? y : Math.Max(max.Value, y);
                }
            }

            return (min?.ToString(), max?.ToString());
        }
    }
}
