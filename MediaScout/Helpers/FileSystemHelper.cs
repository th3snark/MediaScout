using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace MediaScout.Helpers
{
    public static partial class FileSystemHelper
    {
        /// <summary>The name of the last folder in a path, such as "Show (2011)".</summary>
        public static string GetDirectoryName(string path) => new DirectoryInfo(path).Name;

        // Windows Explorer-style "natural" sort: runs of digits compare by numeric value rather than
        // character-by-character, so "Season 9" sorts before "Season 10" instead of after it. Used to
        // order season folders and episode files, since Directory.GetDirectories()/GetFiles() return
        // filesystem enumeration order (effectively alphabetic), which misorders anything past 9.
        public static int NaturalCompare(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (Char.IsDigit(a[i]) && Char.IsDigit(b[j]))
                {
                    int iStart = i, jStart = j;
                    while (i < a.Length && Char.IsDigit(a[i])) { i++; }
                    while (j < b.Length && Char.IsDigit(b[j])) { j++; }

                    string aNum = a.Substring(iStart, i - iStart).TrimStart('0');
                    string bNum = b.Substring(jStart, j - jStart).TrimStart('0');

                    if (aNum.Length != bNum.Length)
                    {
                        return aNum.Length - bNum.Length;
                    }

                    int numCompare = String.CompareOrdinal(aNum, bNum);
                    if (numCompare != 0)
                    {
                        return numCompare;
                    }
                }
                else
                {
                    if (a[i] != b[j])
                    {
                        return a[i] - b[j];
                    }

                    i++;
                    j++;
                }
            }

            return (a.Length - i) - (b.Length - j);
        }

        public static string GetValidName(string name, string? replaceChar)
        {
            string invalidChars = Regex.Escape(new string(Path.GetInvalidFileNameChars()));

            //Replace and multiple whitespaces charcters with a single a single space character
            string result = WhitespaceRunRegex().Replace(name, " ");

            //Insert a space in front of any invalid character that is not immediatley proceeded with a space or another invalid character
            result = Regex.Replace(result, $"([^ {invalidChars}])([{invalidChars}])", "$1 $2");

            //Replace all groups of one or more invalid charactes with a single replacement character
            result = Regex.Replace(result, $"[{invalidChars}]+", replaceChar ?? string.Empty);

            return result;
        }

        // Removes a bracket group - () or [] - that ends up with nothing but whitespace inside once a
        // naming token substitutes to empty (e.g. a movie/show with no known year), rather than leaving
        // a literal "Title ()" on disk. Only matches a bracket pair with nothing but whitespace between
        // them, so real content - including a title that genuinely contains "(1979)" - is never touched.
        public static string RemoveEmptyBracketGroups(string name)
        {
            string result = EmptyBracketGroupRegex().Replace(name, string.Empty);
            return WhitespaceRunRegex().Replace(result, " ");
        }

        // Drops a bracketed year - "(2011)" or "[2011]" - that repeats a year already earlier in the name, so a
        // provider title that already carries its year ("The Bridge (2011)") doesn't become "The Bridge (2011)
        // (2011)" once a "({1})" year token is appended. Only a *later bracketed* repeat is ever removed; the
        // first occurrence and differing years (a range such as "2005-2023" is never a bracketed single year)
        // are always kept.
        //
        // By default the earlier occurrence must itself be bracketed, so a title that merely contains its own
        // release year - "Dracula 2000 (2000)", "1984 (1984)" - keeps the year that tells versions apart. A season
        // folder passes countBareYears: there a bare year IS the season number ("Season 2023" from a year-numbered
        // show such as Storyville), and "Season 2023 (2023)" should become "Season 2023".
        public static string RemoveDuplicateYears(string name, bool countBareYears = false)
        {
            return BracketedYearRegex().Replace(name, match =>
            {
                string year = match.Groups[1].Value;
                string before = name.Substring(0, match.Index);
                string earlier = countBareYears ? $@"(?<!\d){year}(?!\d)" : $@"[\(\[]\s*{year}\s*[\)\]]";
                return Regex.IsMatch(before, earlier) ? string.Empty : match.Value;
            });
        }

        private static readonly HashSet<string> ReservedDeviceNames =
        [
            with(StringComparer.OrdinalIgnoreCase),
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        ];

        // GetValidName only removes characters Windows rejects. It still lets through a name made of dots only ("."/".."
        // would point at the parent folder), a name Windows silently trims (trailing dots and spaces, which would leave the
        // name on disk different from the one the app expects) and a reserved device name ("CON", "NUL", "COM1", also with
        // an extension: "CON.mkv"), none of which can be created as an ordinary folder or file. Folders pass trimEnd so a
        // title such as "S.H.I.E.L.D." becomes "S.H.I.E.L.D"; file names do not, because an extension follows them.
        public static string MakeSafePathComponent(string name, bool trimEnd)
        {
            // A blank name stays blank: callers use that to mean "this format has no result".
            if (String.IsNullOrWhiteSpace(name))
            {
                return name;
            }

            if (trimEnd)
            {
                name = name.TrimEnd('.', ' ');
            }

            if (name.Length == 0 || name.All(c => c == '.' || c == ' '))
            {
                return "_";
            }

            int firstDot = name.IndexOf('.');
            string stem = (firstDot < 0 ? name : name[..firstDot]).TrimEnd(' ');
            return ReservedDeviceNames.Contains(stem) ? "_" + name : name;
        }

        // Strips a trailing run of whitespace and/or hyphen characters left dangling once a trailing
        // separator's own token (or the empty bracket group around it) is gone - e.g. "Show - " or
        // "Show -" left over from a "{0} - ({1})"-style pattern with no year.
        public static string TrimTrailingSeparators(string name) =>
            TrailingSeparatorsRegex().Replace(name, string.Empty);

        // Reads the season number out of a season folder name. Prefers the digits that follow one of
        // the Season keywords (e.g. "Season 04" in "The Bridge (2011) - Season 04 (2011)") so a
        // year in the Series Name or Season Format is never mistaken for the season; only when no
        // keyword is present does it fall back to the first run of digits. Null if there are none.
        public static int? TryGetSeasonNumber(string name, string? seasonKeywordList)
        {
            int? byKeyword = TryGetSeasonNumberByKeyword(name, seasonKeywordList);
            if (byKeyword.HasValue)
            {
                return byKeyword;
            }

            Match digits = DigitRunRegex().Match(name);
            return digits.Success && int.TryParse(digits.Value, out int number) ? number : null;
        }

        // Just the keyword half of TryGetSeasonNumber: the digits after a Season keyword, or null when
        // the name has no such keyword (never falls back to some other run of digits).
        public static int? TryGetSeasonNumberByKeyword(string name, string? seasonKeywordList)
        {
            string[] keywords = SplitKeywordList(seasonKeywordList ?? string.Empty);
            if (keywords.Length == 0)
            {
                return null;
            }

            string alternation = string.Join("|", keywords.Select(Regex.Escape));
            Match keywordMatch = Regex.Match(name, $"(?:{alternation}).{{0,1}}([0-9]+)", RegexOptions.IgnoreCase);
            return keywordMatch.Success && int.TryParse(keywordMatch.Groups[1].Value, out int keywordNumber) ? keywordNumber : null;
        }

        // True when a folder name is the Specials folder: exactly one of the Specials keywords, shaped
        // like the Special Name Format (so "Specials (2005-2023)" counts, year range and all), or
        // carrying a Specials keyword as a word of its own (see HasSpecialsKeyword).
        public static bool IsSpecialsFolderName(string name, string? specialsKeywordList, string? specialNameFormat, int seasonNumZeroPadding)
        {
            if (Array.Exists(SplitKeywordList(specialsKeywordList ?? string.Empty), k => string.Equals(name, k, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(specialNameFormat) && BuildSpecialsFolderDetectionRegex(specialNameFormat, seasonNumZeroPadding).IsMatch(name))
            {
                return true;
            }

            return HasSpecialsKeyword(name, specialsKeywordList);
        }

        // True when a Specials keyword is a word of its own in the name and every number in it is a four-digit year: a Specials
        // folder named under an earlier Special Format ("Green Wing - Specials", "Green Wing (2004) - Specials") that the current
        // format no longer produces. Any other number (a season, "Special Ops 01") means it is not the Specials folder.
        public static bool HasSpecialsKeyword(string name, string? specialsKeywordList)
        {
            string[] keywords = SplitKeywordList(specialsKeywordList ?? string.Empty);
            if (keywords.Length == 0)
            {
                return false;
            }

            string alternation = string.Join("|", keywords.Select(Regex.Escape));
            return Regex.IsMatch(name, $@"(?<![\p{{L}}\p{{N}}])(?:{alternation})(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase)
                && DigitRunRegex().Matches(name).All(m => m.Length == 4);
        }

        // The season number a folder name stands for: the digits after a Season keyword; 0 for the
        // Specials folder (checked before any bare-digits fallback, so a year in a Specials folder name
        // is never read as a season number); otherwise the first run of digits; -1 when there are none.
        public static int GetSeasonNumber(string name, string? seasonKeywordList, string? specialsKeywordList, string? specialNameFormat, int seasonNumZeroPadding)
        {
            int? byKeyword = TryGetSeasonNumberByKeyword(name, seasonKeywordList);
            if (byKeyword.HasValue)
            {
                return byKeyword.Value;
            }

            if (IsSpecialsFolderName(name, specialsKeywordList, specialNameFormat, seasonNumZeroPadding))
            {
                return 0;
            }

            return TryGetSeasonNumber(name, seasonKeywordList) ?? -1;
        }

        // Splits a pipe-separated keyword setting (e.g. "Season|Seasons") into trimmed, non-empty
        // literal alternatives - never interpreted as regex syntax by callers, so a user's text can't
        // be mistaken for regex metacharacters or break group-index assumptions downstream.
        public static string[] SplitKeywordList(string value) =>
            value.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        // Builds a case-insensitive regex that recognizes a folder name built from Special Name
        // Format, without needing the actual Series Name TVScout.GetSpecialFolderName would use to
        // compute an exact expected name - {0} (Series Name) matches any non-empty text, {1} (Season
        // Number) matches the fixed zero-padded "0" a Specials folder always uses, and {2}/{3}
        // (Start/End Year) each match an optional 4-digit year, since a Specials folder's episode
        // dates aren't necessarily known yet at this point. Used by GUITypes.TVShow.LoadSeasons to
        // recognize an already-renamed Specials folder for browsing, where full season/episode data -
        // which TVScout.ProcessSeasonDirectory's own exact-match fallback relies on - isn't loaded.
        public static Regex BuildSpecialsFolderDetectionRegex(string format, int seasonNumZeroPadding)
        {
            string seasonToken = "0".PadLeft(seasonNumZeroPadding, '0');
            string[] parts = Regex.Split(format ?? string.Empty, @"(\{[0-3]\})");
            string pattern = "^";

            foreach (string part in parts)
            {
                pattern += part switch
                {
                    "{0}" => ".+",
                    "{1}" => Regex.Escape(seasonToken),
                    "{2}" or "{3}" => "(?:[0-9]{4})?",
                    _ => Regex.Escape(part),
                };
            }

            return new Regex(pattern + "$", RegexOptions.IgnoreCase);
        }

        // The backdrop file already in a folder, or null when there is none. Process writes fanart.jpg (Kodi/XBMC)
        // always and backdrop.jpg (MyMovies/Emby) only when that format is on, so both can exist. When they do, the
        // one for the enabled format is shown: fanart.jpg when only Kodi/XBMC is on, otherwise backdrop.jpg (both
        // formats on, or neither, keeps the long-standing backdrop.jpg first).
        public static string? FindExistingBackdrop(string folder, bool saveMyMoviesMeta, bool saveXbmcMeta)
        {
            string myMovies = Path.Combine(folder, "backdrop.jpg");
            string fanart = Path.Combine(folder, "fanart.jpg");
            bool hasMyMovies = File.Exists(myMovies);
            bool hasFanart = File.Exists(fanart);

            if (hasMyMovies && hasFanart)
            {
                return saveXbmcMeta && !saveMyMoviesMeta ? fanart : myMovies;
            }

            return hasMyMovies ? myMovies : hasFanart ? fanart : null;
        }

        // Builds a case-insensitive regex for a season folder named from a Season Name Format that no
        // longer contains a Season keyword (e.g. "{1}" or "S{1}"), or null when the format cannot identify
        // a season: without a {1} (Season Number) token every folder would look the same. {1} matches the
        // number (at least the zero-padding width), {0} any non-empty text, {2}/{3} an optional 4-digit
        // year and {4} (Season Name) any text. Anchored, so "{1}" matches "2023" but not "2023 Extras" or
        // "1080p". A bare numeric folder is still ambiguous with other numeric folders, which is why this
        // is only a listing fallback behind the Season keyword check.
        public static Regex? BuildSeasonFolderDetectionRegex(string? format, int seasonNumZeroPadding)
        {
            if (string.IsNullOrWhiteSpace(format) || !format.Contains("{1}", StringComparison.Ordinal))
            {
                return null;
            }

            string[] parts = Regex.Split(format, @"(\{[0-4]\})");
            string pattern = "^";

            foreach (string part in parts)
            {
                pattern += part switch
                {
                    "{0}" => ".+",
                    "{1}" => $"[0-9]{{{Math.Max(1, seasonNumZeroPadding)},}}",
                    "{2}" or "{3}" => "(?:[0-9]{4})?",
                    "{4}" => ".*",
                    _ => Regex.Escape(part),
                };
            }

            return new Regex(pattern + "$", RegexOptions.IgnoreCase);
        }

        // TMDB/TVDB cast/crew names can include characters that are illegal in a Windows file/
        // directory name (e.g. a stunt/nickname credit like Vladimir "Furdo" Furdik) - System.Drawing's
        // Bitmap.Save throws the unhelpful "A generic error occurred in GDI+." for an invalid
        // destination path, not a clear IOException, so this must be sanitized before it ever reaches
        // a file path. Shared by PersonXML and GUITypes.Person so both person-image path builders stay
        // in sync (see project memory project_tv_crew_gdi_crash_fix_2026-08-27 for why this exists).
        public static string? SanitizeFileNameComponent(string? name)
        {
            if (String.IsNullOrEmpty(name))
            {
                return name;
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (chars[i] == ' ' || Array.IndexOf(invalidChars, chars[i]) >= 0)
                {
                    chars[i] = '_';
                }
            }

            return new String(chars);
        }

        // Properties.Settings.Default.FileNameReplaceChar is persisted through this encoded form
        // (rather than the literal character) because .NET's user.config writer (LocalFileSettingsProvider)
        // corrupts String user settings whose saved value is entirely whitespace: on Save it silently
        // substitutes its own XML indentation for the value instead of writing it, so a lone space or tab
        // typed into the Settings dialog is permanently lost the next time the app starts. Encoding to a
        // \uXXXX escape keeps the persisted text always non-whitespace so it round-trips exactly, for any
        // character - not just the historically-common "-"/"_" replacement characters.
        public static string EncodeFilenameReplaceChar(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : $"\\u{(int)text[0]:X4}";
        }

        public static string DecodeFilenameReplaceChar(string stored)
        {
            if (string.IsNullOrEmpty(stored))
            {
                return string.Empty;
            }

            if (stored.Length == 6 && stored.StartsWith("\\u", StringComparison.Ordinal))
            {
                try
                {
                    return char.ConvertFromUtf32(Convert.ToInt32(stored.Substring(2), 16));
                }
                catch (FormatException) { }
                catch (OverflowException) { }
            }

            // A legacy (pre-encoding) value, or one already corrupted by the whitespace-serialization bug
            // described above. Only trust it if it's unambiguously a single real character - otherwise fall
            // back to blank rather than risk treating stray formatting whitespace as the actual character.
            return stored.Length == 1 && !char.IsWhiteSpace(stored[0]) ? stored : string.Empty;
        }

        /// <summary>
        /// True when <paramref name="currentFileName"/> is already a numbered duplicate of the wanted name ("Name #2.mkv" for
        /// "Name" + ".mkv"). Such a file must be left as it is while the plain name is taken by another file: re-processing the
        /// folder would otherwise move it to the next free number, and back, on every pass without ever finishing.
        /// </summary>
        public static bool IsNumberedDuplicateName(string currentFileName, string wantedName, string extension) =>
            Regex.IsMatch(currentFileName, "^" + Regex.Escape(wantedName) + @" #\d+" + Regex.Escape(extension) + "$", RegexOptions.IgnoreCase);

        /// <summary>
        /// <paramref name="path"/> itself when nothing is there, otherwise the first free "Name #2.ext", "Name #3.ext", ... beside it.
        /// A video moved into a folder must never replace (or ask to replace) a different file that is already there.
        /// </summary>
        public static string GetFreeNumberedPath(string path)
        {
            if (!File.Exists(path))
            {
                return path;
            }

            string directory = Path.GetDirectoryName(path) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            for (int i = 2; i <= 100; i++)
            {
                string candidate = Path.Combine(directory, String.Format("{0} #{1}{2}", name, i, extension));
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return path;
        }

        /// <summary>
        /// Moves a folder's contents into another folder. Returns true when the source folder was left empty and removed.
        /// A file already at the destination is never overwritten (see <see cref="CopyDirectory"/>).
        /// </summary>
        public static bool MergeDirectories(string sourcePath, string targetPath, bool overwrite)
        {
            if (Directory.Exists(targetPath))
            {
                return MergeIntoExisting(sourcePath, targetPath);
            }

            Directory.Move(sourcePath, targetPath);
            return false;
        }

        private static bool MergeIntoExisting(string sourcePath, string targetPath)
        {
            if (!string.Equals(sourcePath, targetPath, StringComparison.OrdinalIgnoreCase))
            {
                CopyDirectory(new DirectoryInfo(sourcePath), new DirectoryInfo(targetPath), false);
            }
            else if (sourcePath != targetPath)
            {
                // The names differ only by case ("slow horses (2022)" -> "Slow Horses (2022)"): fix the case, through a temporary
                // name because Windows treats the two as the same folder. It never asks - Process batches must not stop for it.
                string temporaryPath = $"{targetPath}_{Guid.NewGuid():N}";
                Directory.Move(sourcePath, temporaryPath);
                Directory.Move(temporaryPath, targetPath);
            }

            DirectoryInfo source = new(sourcePath);
            if (source.EnumerateFileSystemInfos().Any())
            {
                return false;
            }

            source.Delete();
            return true;
        }

        public static void CopyDirectory(DirectoryInfo sourceDirectoryInfo, DirectoryInfo targetDirectoryInfo, bool overwrite)
        {
            foreach (DirectoryInfo subfolder in sourceDirectoryInfo.GetDirectories())
            {
                // CreateSubdirectory is a no-op that returns the existing folder when the destination already
                // has one of that name, and creates it otherwise - so merging a folder whose subfolder is missing
                // from the destination (a Season folder only one side has) no longer tries to move files into a
                // folder that does not exist.
                CopyDirectory(subfolder, targetDirectoryInfo.CreateSubdirectory(subfolder.Name), overwrite);

                // Everything in it has moved across, so drop the emptied shell - otherwise the source folder
                // is never judged empty by MergeDirectories and a dead "Season 1" folder is left behind.
                // Only a folder with no files and no subfolders is removed; anything left (a declined
                // overwrite, say) keeps its folder.
                if (!subfolder.EnumerateFileSystemInfos().Any())
                {
                    subfolder.Delete();
                }
            }

            foreach (FileInfo file in sourceDirectoryInfo.GetFiles())
            {
                file.MoveTo(PathToMoveInto(Path.Combine(targetDirectoryInfo.FullName, file.Name)));
            }
        }

        // Where an incoming file goes when it is meant for targetPath. Nothing already there is ever overwritten or deleted,
        // and nothing asks the user: a Process batch must not stop for this, whatever the Overwrite setting says.
        private static string PathToMoveInto(string targetPath)
        {
            if (!File.Exists(targetPath))
            {
                return targetPath;
            }

            // Per-title overrides are user-authored: the destination's stay as they are, and the incoming ones are kept beside
            // them as ".previous" rather than lost.
            if (Path.GetFileName(targetPath).Equals(TitleOverridesStore.FileName, StringComparison.OrdinalIgnoreCase))
            {
                string previousPath = targetPath + ".previous";
                return File.Exists(previousPath) ? $"{targetPath}.{DateTime.Now:yyyyMMddHHmmss}.previous" : previousPath;
            }

            // A different file of the same name is already there: the incoming file keeps a numbered name beside it.
            return GetFreeNumberedPath(targetPath);
        }

        /// <summary>
        /// Chooses the name a video file is renamed to. A video is never replaced just because another file's new name lands on
        /// the same path: when the name is taken by a different file, "#2", "#3" and so on are tried, up to "#100". A name that
        /// is taken only because it is this very file under different capitalisation is left as it is. The returned path may
        /// still exist, when every name was taken; callers must check before moving anything.
        /// </summary>
        public static (string Name, string Path) FindUnusedVideoName(string directory, string newName, string extension, string currentFullPath)
        {
            string name = newName;
            string path = System.IO.Path.Combine(directory, newName + extension);
            bool sameFileDifferentCase = File.Exists(path) && string.Equals(path, currentFullPath, StringComparison.OrdinalIgnoreCase);
            if (sameFileDifferentCase)
            {
                return (name, path);
            }

            for (int number = 2; File.Exists(path) && number <= 100; number++)
            {
                name = $"{newName} #{number}";
                path = System.IO.Path.Combine(directory, name + extension);
            }

            return (name, path);
        }

        /// <summary>
        /// True when a file is at <paramref name="path"/> and it is not <paramref name="currentFullPath"/> itself. The same file
        /// under different capitalisation is not taken: renaming it only changes how its name is written.
        /// </summary>
        public static bool IsTakenByAnotherFile(string path, string currentFullPath) =>
            File.Exists(path) && !string.Equals(path, currentFullPath, StringComparison.OrdinalIgnoreCase);

        /// <summary>Creates a hidden folder, unless the folder is already there (whether hidden or not, it is left as it is).</summary>
        public static void CreateHiddenFolderIfMissing(string path)
        {
            if (!Directory.Exists(path))
            {
                CreateHiddenFolder(path);
            }
        }

        public static void CreateHiddenFolder(string path)
        {
            DirectoryInfo folder = Directory.CreateDirectory(path);
            folder.Attributes |= FileAttributes.Hidden;
        }

        /// <summary>
        /// Moves a file. A file already at the target is only replaced when overwrite is true or the user says yes, and the
        /// replaced file goes to the Recycle Bin. Returns the file's info: still the source when nothing was moved.
        /// </summary>
        public static FileInfo MoveFile(FileInfo sourceFileInfo, string targetFilePath, bool overwrite)
        {
            try
            {
                bool targetExists = File.Exists(targetFilePath);

                // A new name that differs from the old one only by case is the same file on Windows, not a file to replace: it is
                // renamed through a temporary name, nothing is deleted and nobody is asked.
                if (targetExists && string.Equals(sourceFileInfo.FullName, targetFilePath, StringComparison.OrdinalIgnoreCase))
                {
                    if (sourceFileInfo.FullName == targetFilePath)
                    {
                        return sourceFileInfo;
                    }

                    string temporaryPath = $"{targetFilePath}_{Guid.NewGuid()}";
                    File.Move(sourceFileInfo.FullName, temporaryPath);
                    File.Move(temporaryPath, targetFilePath);
                    return new FileInfo(targetFilePath);
                }

                if (targetExists && !overwrite && !UserAllowsOverwrite(sourceFileInfo, targetFilePath))
                {
                    return sourceFileInfo;
                }

                // Any other file already at the target goes to the Recycle Bin.
                if (targetExists)
                {
                    DeleteFile(targetFilePath, true);
                }

                sourceFileInfo.MoveTo(targetFilePath);
                return sourceFileInfo;
            }
            catch (Exception exception)
            {
                throw new Exception(exception.Message, exception);
            }
        }

        private static bool UserAllowsOverwrite(FileInfo source, string targetFilePath) =>
            AppMessageBox.Show($"Do you want to overwrite\n\n{source}\n\nwith\n\n{targetFilePath}", MessageCaptions.OverwriteFile, System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question) == System.Windows.MessageBoxResult.Yes;

        /// <summary>True when the file was moved.</summary>
        public static bool MoveFile(string sourceFilePath, string targetFilePath, bool overwrite) =>
            MoveFile(new FileInfo(sourceFilePath), targetFilePath, overwrite).FullName != sourceFilePath;

        public static void DeleteFile(string path, bool sendToRecycleBin) =>
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, sendToRecycleBin ? RecycleOption.SendToRecycleBin : RecycleOption.DeletePermanently);

        [GeneratedRegex(@"\s+")]
        private static partial Regex WhitespaceRunRegex();

        [GeneratedRegex(@"\(\s*\)|\[\s*\]")]
        private static partial Regex EmptyBracketGroupRegex();

        [GeneratedRegex(@"\s*[\(\[]\s*((?:19|20)\d{2})\s*[\)\]]")]
        private static partial Regex BracketedYearRegex();

        [GeneratedRegex(@"[\s-]+$")]
        private static partial Regex TrailingSeparatorsRegex();

        [GeneratedRegex("[0-9]+")]
        private static partial Regex DigitRunRegex();
    }
}
