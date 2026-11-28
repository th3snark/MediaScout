using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Text.Json;
using MediaScout.Models;

namespace MediaScout.Helpers
{
    // Presets carry every option the Settings dialog shows except folder paths (library, drop-box,
    // cache and subtitle folders belong to one machine) and keys/logins (secrets must never land in a
    // preset file someone might share). Internal state such as FirstRun, column widths and gallery view
    // modes, which the dialog does not show, is left out too. A setting added to the dialog means adding
    // its name to IncludedSettingNames below; this is a manual step by design, so a future path/secret
    // setting is never swept in automatically, and SettingsCoverageTests fails until it is decided.
    public static class PresetHelper
    {
        public const string DefaultPresetName = "Default";

        // Built-in presets get fixed, explicit filenames (numbered 01-05, decoupled from
        // SanitizeToFileName(Name)) so they always list in the dropdown in feature-progression
        // order regardless of any future name-wording tweaks - see ListPresets' FileName-based
        // sort below. User-created presets (Save As New) still get their filename derived from
        // Name via the public SavePreset(Preset) overload.
        private const string DefaultPresetFileName = "01_Default.json";

        // Ramp-up stock presets, seeded once via EnsureStockPresetsSeeded - each entry is the
        // *full* set of overrides on top of the factory defaults (not just the delta from the
        // previous tier), since BuildStockPreset always starts fresh from CaptureDeclaredDefaults().
        // Names/descriptions match the Settings > Metadata panel's own "Kodi" and
        // "Emby/Jellyfin" checkbox labels (SettingsMetadataPanel.xaml) - those are
        // this app's two actual supported ecosystems (see MediaScout.csproj's own <Description>),
        // not "NFO" (both formats write NFO/XML) or the legacy "My Movies" naming.
        private static readonly (string Name, string FileName, string Description, Dictionary<string, object> Overrides)[] StockPresetDefinitions =
        {
            ("Organize + Artwork",
             "02_Organize_+_Artwork.json",
             "Adds movie/show/season/episode poster and backdrop downloads on top of rename/move-only " +
             "organizing. Still no NFO/XML metadata files or cast/crew images.",
             new Dictionary<string, object>(StringComparer.Ordinal)
             {
                 ["GetMoviePosters"] = true,
                 ["GetSeriesPosters"] = true,
                 ["GetSeasonPosters"] = true,
                 ["GetEpisodePosters"] = true,
                 ["AutoSelectMovieTitle"] = true,
                 ["AutoSelectTVShowTitle"] = true,
             }),
            ("Organize + Artwork + Metadata (Kodi)",
             "03_Organize_+_Artwork_+_Metadata_(Kodi).json",
             "Everything in \"Organize + Artwork\" plus Kodi-compatible NFO metadata and " +
             "per-file thumbnail images, so Kodi can read cast, plot, ratings, and more. " +
             "Cast/crew images still off.",
             new Dictionary<string, object>(StringComparer.Ordinal)
             {
                 ["GetMoviePosters"] = true,
                 ["GetSeriesPosters"] = true,
                 ["GetSeasonPosters"] = true,
                 ["GetEpisodePosters"] = true,
                 ["SaveXBMCMeta"] = true,
                 ["GetMovieFilePosters"] = true,
                 ["AutoSelectMovieTitle"] = true,
                 ["AutoSelectTVShowTitle"] = true,
             }),
            ("Organize + Artwork + Metadata (Emby/Jellyfin)",
             "04_Organize_+_Artwork_+_Metadata_(Emby_Jellyfin).json",
             "Everything in \"Organize + Artwork\" plus Emby/Jellyfin-compatible NFO/XML " +
             "metadata files, so those apps can read cast, plot, ratings, and more. Cast/crew images " +
             "still off.",
             new Dictionary<string, object>(StringComparer.Ordinal)
             {
                 ["GetMoviePosters"] = true,
                 ["GetSeriesPosters"] = true,
                 ["GetSeasonPosters"] = true,
                 ["GetEpisodePosters"] = true,
                 ["SaveMyMoviesMeta"] = true,
                 ["AutoSelectMovieTitle"] = true,
                 ["AutoSelectTVShowTitle"] = true,
             }),
            ("Full Automation",
             "05_Full_Automation.json",
             "Maximum automation: every poster/backdrop/banner variant, Kodi and " +
             "Emby/Jellyfin metadata files, cast & crew headshots, and Silent Mode " +
             "enabled so MediaScout auto-picks the best match and overwrites without prompting. " +
             "Fastest to run, but not recommended until you've verified MediaScout picks the right " +
             "matches for your library.",
             new Dictionary<string, object>(StringComparer.Ordinal)
             {
                 ["GetMoviePosters"] = true,
                 ["GetSeriesPosters"] = true,
                 ["GetSeasonPosters"] = true,
                 ["GetEpisodePosters"] = true,
                 ["SaveXBMCMeta"] = true,
                 ["GetMovieFilePosters"] = true,
                 ["SaveMyMoviesMeta"] = true,
                 ["SaveMovieActors"] = true,
                 ["SaveMovieCrew"] = true,
                 ["SaveTVActors"] = true,
                 ["SaveTVCrew"] = true,
                 ["DownloadAllMovieImages"] = true,
                 ["DownloadAllMoviePosters"] = true,
                 ["DownloadAllMovieBackdrops"] = true,
                 ["DownloadAllTVImages"] = true,
                 ["DownloadAllTVPosters"] = true,
                 ["DownloadAllTVBackdrops"] = true,
                 ["DownloadAllTVBanners"] = true,
                 ["DownloadAllTVSeasonPosters"] = true,
                 ["DownloadAllTVSeasonBackdrops"] = true,
                 ["DownloadAllTVSeasonBanners"] = true,
                 ["SilentMode"] = true,
                 ["OverWriteFiles"] = true,
                 ["AutoSelectMovieTitle"] = true,
                 ["AutoSelectTVShowTitle"] = true,
                 ["ForceEnterSearchTerm"] = false,
             }),
        };

        // Exposed so the Settings dialog can name the stock presets in its "Restore Stock Presets"
        // confirmation without duplicating the list above.
        public static readonly IReadOnlyList<string> StockPresetNames =
            StockPresetDefinitions.Select(d => d.Name).ToArray();

        public static readonly IReadOnlyList<string> IncludedSettingNames = new[]
        {
            // General
            "AllowedFileTypes", "AllowedSubtitles", "FileNameReplaceChar", "OverWriteFiles",
            "SilentMode", "CheckForUpdatesOnStartup", "Language",
            "StartTab", "StartMaximised", "AppFontSize", "ShowSessionBadges", "KeepSessionBadges",
            // Metadata
            "SearchTermFilters", "ForceUpdate", "AutoSelectMovieTitle", "AutoSelectTVShowTitle",
            "ForceEnterSearchTerm", "SaveXBMCMeta", "SaveMyMoviesMeta",
            // Movies
            "GetMoviePosters", "GetMovieFilePosters", "MoveMovieFiles", "DownloadAllMovieImages",
            "DownloadAllMoviePosters", "DownloadAllMovieBackdrops", "SaveMovieActors", "SaveMovieCrew",
            "FetchTechnicalInfo", "RenameMovieFiles", "MovieFileNameFormat", "MovieFolderNameFormat",
            // TV Shows
            "GetSeriesPosters", "GetSeasonPosters", "GetEpisodePosters", "MoveTVFiles",
            "SaveTVActors", "SaveTVCrew", "FetchTVTechnicalInfo", "SeasonFolderName", "SpecialsFolderName",
            "DownloadAllTVImages", "DownloadAllTVPosters", "DownloadAllTVBackdrops", "DownloadAllTVBanners",
            "DownloadAllTVSeasonPosters", "DownloadAllTVSeasonBackdrops", "DownloadAllTVSeasonBanners",
            "RenameTVFiles", "TVFileNameFormat", "TVFolderNameFormat", "SeasonNameFormat", "SpecialNameFormat", "SeasonNumZeroPadding", "SeasonFolderNumZeroPadding", "EpisodeNumZeroPadding",
            // Subtitles (CustomSubtitleFolder excluded - a machine-specific path, like the other
            // folder-path settings below)
            "DownloadMovieSubtitles", "DownloadTVSubtitles", "SubtitleLanguages",
            "DownloadForcedSubtitles", "DownloadSdhSubtitles", "AutoSelectSubtitle",
            "SubtitleExcludeMachineTranslated", "SubtitleStorageLocation",
            // Folder Monitoring (behavior toggle only - not the watched paths)
            "TVFSWatcher", "MovieFSWatcher",
            // Cache
            "ImagesByNameEnabled",
            // Transcript
            "TranscriptExportFormat", "TranscriptDockMode",
        };

        // Most whitelisted settings are already human-readable as stored (a filename format, a
        // folder name, a boolean). These two aren't: Language is a positional index into
        // languages.xml, and FileNameReplaceChar is persisted as a \uXXXX escape (see
        // FileSystemHelper.EncodeFilenameReplaceChar for why). Converting them to/from a readable
        // form here keeps preset files legible without changing how the live settings are stored.
        private static readonly Dictionary<string, Func<object, object>> ToPresetValueConverters = new(StringComparer.Ordinal)
        {
            ["Language"] = raw => LanguageHelper.GetLanguageName(Convert.ToInt32(raw)) ?? raw.ToString() ?? string.Empty,
            ["FileNameReplaceChar"] = raw => FileSystemHelper.DecodeFilenameReplaceChar(RawToString(raw) ?? string.Empty),
        };

        // Returns null when a stored human-readable value can't be resolved back to a live setting
        // (e.g. a language name that no longer exists in languages.xml) - ApplyToLiveSettings treats
        // that the same as a missing key: leave the current value untouched rather than guess.
        private static readonly Dictionary<string, Func<object, object?>> FromPresetValueConverters = new(StringComparer.Ordinal)
        {
            ["Language"] = raw => LanguageHelper.GetLanguageIndex(RawToString(raw)),
            ["FileNameReplaceChar"] = raw => FileSystemHelper.EncodeFilenameReplaceChar(RawToString(raw) ?? string.Empty),
        };

        private static string? RawToString(object raw) => raw is JsonElement element ? element.GetString() : raw?.ToString();

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

        public static string PresetsFolder =>
            UserDataLocations.PresetsFolder;

        private static string CurrentAppVersion =>
            System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty;

        public static void EnsureFolderExists() => Directory.CreateDirectory(PresetsFolder);

        public static bool IsReservedName(string name) =>
            string.Equals(name?.Trim(), DefaultPresetName, StringComparison.OrdinalIgnoreCase)
            || StockPresetNames.Contains(name?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        public static string SanitizeToFileName(string presetName) =>
            FileSystemHelper.SanitizeFileNameComponent(presetName.Trim()) + ".json";

        public static Dictionary<string, object> CaptureCurrentSettings()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (string name in IncludedSettingNames)
            {
                object raw = Properties.Settings.Default[name];
                result[name] = ToPresetValueConverters.TryGetValue(name, out var convert) ? convert(raw) : raw;
            }
            return result;
        }

        /// <summary>
        /// The names of the preset settings whose values differ between a saved preset and the live settings (both in the preset's
        /// readable form, as <see cref="CaptureCurrentSettings"/> returns). A name missing from the preset is ignored, as
        /// <see cref="ApplyToLiveSettings"/> leaves it untouched, so an older preset file never looks modified for no reason.
        /// </summary>
        public static IReadOnlyList<string> Differences(Dictionary<string, object> saved, Dictionary<string, object> live)
        {
            List<string> changed = [];
            foreach (string name in IncludedSettingNames)
            {
                if (saved.TryGetValue(name, out object? savedValue)
                    && live.TryGetValue(name, out object? liveValue)
                    && !string.Equals(Comparable(savedValue), Comparable(liveValue), StringComparison.Ordinal))
                {
                    changed.Add(name);
                }
            }

            return changed;
        }

        // A value read back from a preset file is a JsonElement; a live one is a plain bool/int/string. Both reduce to the same text.
        private static string Comparable(object? value) => value switch
        {
            null => string.Empty,
            JsonElement { ValueKind: JsonValueKind.True } => "true",
            JsonElement { ValueKind: JsonValueKind.False } => "false",
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString() ?? string.Empty,
            JsonElement { ValueKind: JsonValueKind.Null } => string.Empty,
            JsonElement element => element.GetRawText(),
            bool flag => flag ? "true" : "false",
            IFormattable formattable => formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty,
        };

        // Reads only the declared defaults (SettingsProperty metadata) - never touches the live
        // Properties.Settings.Default singleton - so Default.json always reflects MediaScout's
        // factory configuration regardless of what the user has since changed it to.
        public static Dictionary<string, object> CaptureDeclaredDefaults()
        {
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (string name in IncludedSettingNames)
            {
                SettingsProperty property = Properties.Settings.Default.Properties[name];
                string? raw = (string?)property.DefaultValue;

                object value = (string.IsNullOrEmpty(raw)
                    ? (property.PropertyType == typeof(string) ? string.Empty : Activator.CreateInstance(property.PropertyType))
                    : TypeDescriptor.GetConverter(property.PropertyType).ConvertFromInvariantString(raw))!;

                result[name] = ToPresetValueConverters.TryGetValue(name, out var convert) ? convert(value) : value;
            }
            return result;
        }

        // Iterates the current code whitelist (not the preset's own keys), so a name missing from
        // an older preset file is left untouched, and a name in the file that's no longer
        // whitelisted (a deprecated setting) is never looked at. Does not call Save() - that's the
        // caller's responsibility, keeping this a pure apply-in-memory step.
        public static void ApplyToLiveSettings(Dictionary<string, object> settingsValues)
        {
            if (settingsValues == null)
            {
                return;
            }

            // A preset saved before the MovieDirectoryNameFormat -> MovieFolderNameFormat rename
            // still has its value under the old key; alias it onto the new one so applying that old
            // preset doesn't silently leave the user's custom movie folder-naming pattern at its
            // just-loaded default.
            if (!settingsValues.ContainsKey("MovieFolderNameFormat") && settingsValues.TryGetValue("MovieDirectoryNameFormat", out object? legacyMovieFolderFormat))
            {
                settingsValues["MovieFolderNameFormat"] = legacyMovieFolderFormat;
            }

            foreach (string name in IncludedSettingNames)
            {
                if (!settingsValues.TryGetValue(name, out object? raw))
                {
                    continue;
                }

                try
                {
                    if (FromPresetValueConverters.TryGetValue(name, out var convert))
                    {
                        object? converted = convert(raw!);
                        if (converted == null)
                        {
                            continue; // couldn't resolve a human-readable value back to a live setting - leave it untouched
                        }
                        Properties.Settings.Default[name] = converted;
                    }
                    else
                    {
                        Type targetType = Properties.Settings.Default.Properties[name].PropertyType;
                        Properties.Settings.Default[name] = CoerceValue(raw!, targetType)!;
                    }
                }
                catch
                {
                    // one bad value in an otherwise-valid preset shouldn't abort applying the rest
                }
            }
        }

        private static object? CoerceValue(object raw, Type targetType)
        {
            if (raw is JsonElement element)
            {
                if (targetType == typeof(bool))
                {
                    return element.GetBoolean();
                }
                if (targetType == typeof(int))
                {
                    return element.GetInt32();
                }
                if (targetType == typeof(double))
                {
                    return element.GetDouble();
                }
                return element.GetString();
            }

            return targetType.IsInstanceOfType(raw) ? raw : TypeDescriptor.GetConverter(targetType).ConvertFrom(raw.ToString() ?? string.Empty);
        }

        public static void SavePreset(Preset preset) => SavePreset(preset, SanitizeToFileName(preset.Name));

        // Built-in presets (Default + stock) call this directly with their fixed, explicit
        // filename so a future name-wording tweak never silently orphans the old file - see the
        // comment on DefaultPresetFileName above.
        private static void SavePreset(Preset preset, string fileName)
        {
            EnsureFolderExists();
            preset.MediaScoutVersion = CurrentAppVersion;
            preset.FileName = fileName;

            string json = JsonSerializer.Serialize(preset, SerializerOptions);
            AtomicFile.WriteAllText(Path.Combine(PresetsFolder, preset.FileName), json);
        }

        public static void DeletePreset(string fileName)
        {
            if (string.Equals(fileName, DefaultPresetFileName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string path = Path.Combine(PresetsFolder, fileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        // True if the preset file at path parses and was last written by the running MediaScout
        // version - used to self-heal both Default.json and (as of the stock presets picking up
        // this same check) the 4 stock preset files on a version bump, without churning any of
        // them on every ordinary Settings dialog open once they're already current.
        private static bool IsCurrentVersion(string path)
        {
            try
            {
                Preset? existing = JsonSerializer.Deserialize<Preset>(File.ReadAllText(path), SerializerOptions);
                return existing != null && string.Equals(existing.MediaScoutVersion, CurrentAppVersion, StringComparison.Ordinal);
            }
            catch (JsonException)
            {
                // corrupt - treat like a version mismatch so the caller regenerates it
                return false;
            }
        }

        // Regenerates Default.json only when it's missing, unreadable, or was last written by a
        // different MediaScout version - not on every Settings dialog open - so "restore factory
        // defaults" always tracks the running version's declared defaults without churning the
        // file on every ordinary use.
        public static void EnsureDefaultPresetExists()
        {
            EnsureFolderExists();
            string path = Path.Combine(PresetsFolder, DefaultPresetFileName);

            if (File.Exists(path) && IsCurrentVersion(path))
            {
                return;
            }

            SavePreset(BuildDefaultPreset(), DefaultPresetFileName);
        }

        private static Preset BuildDefaultPreset() => new()
        {
            Name = DefaultPresetName,
            Description = "Organize only: renames and moves files into MediaScout's folder structure, with no " +
                "posters, backdrops, NFO/XML metadata, or cast/crew images. MediaScout's factory-default " +
                "configuration - load this to restore the out-of-the-box behavior.",
            Settings = CaptureDeclaredDefaults(),
        };

        private static Preset BuildStockPreset(string name, string description, Dictionary<string, object> overrides)
        {
            Dictionary<string, object> settings = CaptureDeclaredDefaults();
            foreach (KeyValuePair<string, object> overrideEntry in overrides)
            {
                settings[overrideEntry.Key] = overrideEntry.Value;
            }

            return new Preset { Name = name, Description = description, Settings = settings };
        }

        // Creates each ramp-up stock preset's file the first time MediaScout runs a version that
        // knows about it (tracked per-preset-name, not one global "seeding done" flag, so a future
        // MediaScout version adding a new stock preset still seeds just that new one for existing
        // users). Once seeded, a stock preset also now self-heals on a version mismatch the same
        // way Default.json already does - so a version bump that changes a declared default or
        // adds a newly-whitelisted setting reaches existing users' stock presets without requiring
        // a manual "Restore Built-in Presets" click. A user who deletes a stock preset still isn't
        // silently recreated - the version-mismatch check only touches a file that still exists.
        public static void EnsureStockPresetsSeeded()
        {
            System.Collections.Specialized.StringCollection seededNames =
                Properties.Settings.Default.SeededStockPresetNames ?? [];
            bool changed = false;

            foreach ((string name, string fileName, string description, Dictionary<string, object> overrides) in StockPresetDefinitions)
            {
                if (!seededNames.Contains(name))
                {
                    SavePreset(BuildStockPreset(name, description, overrides), fileName);
                    seededNames.Add(name);
                    changed = true;
                    continue;
                }

                string path = Path.Combine(PresetsFolder, fileName);
                if (File.Exists(path) && !IsCurrentVersion(path))
                {
                    SavePreset(BuildStockPreset(name, description, overrides), fileName);
                }
            }

            if (changed)
            {
                Properties.Settings.Default.SeededStockPresetNames = seededNames;
                Properties.Settings.Default.Save();
            }
        }

        // Unconditionally (re)writes Default plus every stock preset file to their original
        // settings, overwriting any preset currently using one of those names - including one the
        // user has since edited. EnsureDefaultPresetExists/EnsureStockPresetsSeeded already self-heal
        // all 5 files when one is missing, unreadable, or from a different MediaScout version, but a
        // copy that's still valid JSON with matching version metadata - just hand-edited or otherwise
        // altered outside the app - would slip past that check; this covers that gap on demand. It's
        // an explicit, user-initiated reset - wired to the Settings dialog's "Restore Built-in
        // Presets" button, which warns about the overwrite first.
        public static void RestoreBuiltInPresets()
        {
            SavePreset(BuildDefaultPreset(), DefaultPresetFileName);

            System.Collections.Specialized.StringCollection seededNames =
                Properties.Settings.Default.SeededStockPresetNames ?? [];

            foreach ((string name, string fileName, string description, Dictionary<string, object> overrides) in StockPresetDefinitions)
            {
                SavePreset(BuildStockPreset(name, description, overrides), fileName);
                if (!seededNames.Contains(name))
                {
                    seededNames.Add(name);
                }
            }

            Properties.Settings.Default.SeededStockPresetNames = seededNames;
            Properties.Settings.Default.Save();
        }

        public static List<Preset> ListPresets()
        {
            EnsureFolderExists();
            EnsureDefaultPresetExists();

            var results = new List<Preset>();
            foreach (string file in Directory.EnumerateFiles(PresetsFolder, "*.json"))
            {
                try
                {
                    Preset? preset = JsonSerializer.Deserialize<Preset>(File.ReadAllText(file), SerializerOptions);
                    if (preset == null || string.IsNullOrWhiteSpace(preset.Name))
                    {
                        continue;
                    }
                    preset.FileName = Path.GetFileName(file);
                    results.Add(preset);
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
                {
                    // corrupt/unreadable file - skip it, don't blank the whole dropdown
                }
            }

            // Default.json existed but failed to parse into something recognizable as the Default
            // preset (e.g. hand-edited) - regenerate it so a Default preset is always available,
            // not just on first run.
            if (!results.Any(p => p.IsDefault))
            {
                Preset regenerated = BuildDefaultPreset();
                SavePreset(regenerated, DefaultPresetFileName);
                results.Add(regenerated);
            }

            // Sorted by FileName (not Name) so the 01-05 numbered built-ins always list in
            // feature-progression order; a user-created preset's filename is still name-derived
            // (SanitizeToFileName), so custom presets sort alphabetically after the numbered
            // built-ins (digits sort before letters ordinally). IsDefault stays the primary key
            // as a defensive fallback in case Default's file is ever missing its "01_" prefix.
            return results
                .OrderByDescending(p => p.IsDefault)
                .ThenBy(p => p.FileName, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // One-time cleanup for existing installs: earlier versions wrote built-in presets to
        // unnumbered, name-derived filenames (e.g. "Default.json", "Organize_+_Artwork_+_Metadata_
        // (NFO).json") and used "(NFO)"/"(My Movies)" naming. This version numbers them 01-05 (see
        // StockPresetDefinitions/DefaultPresetFileName) and renames the two metadata-format presets
        // to match the Settings > Metadata panel's own "Kodi"/"Emby/Jellyfin"
        // labels. Simply deleting the old files would work for the 2 renamed presets (their new
        // names aren't yet in SeededStockPresetNames, so EnsureStockPresetsSeeded would recreate
        // them) but not the 3 unrenamed ones (already marked seeded under their unchanged name, so
        // nothing would ever recreate them under their new numbered filename) - so this instead
        // reuses RestoreBuiltInPresets to unconditionally rewrite all 5 to their new filenames, then
        // removes whichever legacy files remain. Same "your edits to a built-in preset may be lost"
        // trade-off the "Restore Built-in Presets" button already warns about - there's no "edit an
        // existing preset in place" UI flow, so a legacy-named file only ever held its originally
        // seeded content or a rare hand-edit made outside the app.
        private static readonly string[] LegacyBuiltInFileNames =
        {
            "Default.json",
            "Organize_+_Artwork.json",
            "Organize_+_Artwork_+_Metadata_(NFO).json",
            "Organize_+_Artwork_+_Metadata_(My_Movies).json",
            "Full_Automation.json",
            // Renamed when "XBMC" and "MediaBrowser" were dropped from the labels: the two metadata-format presets.
            "03_Organize_+_Artwork_+_Metadata_(Kodi_XBMC).json",
            "04_Organize_+_Artwork_+_Metadata_(Emby_Jellyfin_MediaBrowser).json",
        };

        public static void MigrateLegacyBuiltInPresetFileNames()
        {
            EnsureFolderExists();

            bool anyLegacyFileExists = LegacyBuiltInFileNames
                .Any(legacyFileName => File.Exists(Path.Combine(PresetsFolder, legacyFileName)));
            if (!anyLegacyFileExists)
            {
                return; // already migrated, or a fresh install that never had the old filenames
            }

            RestoreBuiltInPresets();

            foreach (string legacyFileName in LegacyBuiltInFileNames)
            {
                string legacyPath = Path.Combine(PresetsFolder, legacyFileName);
                if (File.Exists(legacyPath))
                {
                    File.Delete(legacyPath);
                }
            }
        }
    }
}
