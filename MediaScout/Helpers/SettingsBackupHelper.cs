using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;

namespace MediaScout.Helpers
{
    /// <summary>
    /// ApplicationSettingsBase stores user.config in a folder keyed by AssemblyCompany/AssemblyVersion
    /// (e.g. %LOCALAPPDATA%\&lt;Company&gt;\MediaScout_Url_&lt;hash&gt;\&lt;Version&gt;\user.config), so
    /// every version bump - or AssemblyCompany change, see below - would otherwise silently reset
    /// every user-configured setting (MovieFolders/TVFolders included). This mirrors user.config
    /// to/from a fixed, version-independent location so a new version can seed itself from the last
    /// known-good settings before Settings.Default is ever touched.
    ///
    /// The backup deliberately lives under %APPDATA% (Roaming), not %LOCALAPPDATA%\MediaScout: the
    /// Velopack installer treats the whole %LOCALAPPDATA%\MediaScout tree as its own install root
    /// and wipes everything under it except what it manages itself (current/packages) on every
    /// update, confirmed by testing a real 3.1.3 -> 3.1.4 update. %APPDATA%\MediaScout survives
    /// untouched (it's also where ImageDownloadHelper's Cache folder already lives).
    ///
    /// A build that isn't an installed Velopack copy (run from the repo) uses its own "Settings-Dev"
    /// sibling folder instead - see <see cref="UserDataLocations"/> - so testing a dev build can never
    /// rewrite the backup the installed app seeds its next version from. A first dev run with no
    /// backup of its own seeds itself through the orphaned-config scan below, so it still starts from
    /// realistic settings.
    ///
    /// AssemblyCompany is also baked into the per-version folder's path (the 2026-08-14 licensing
    /// change to AssemblyCompany("E2e4") silently moved every existing install from an
    /// %LOCALAPPDATA%\MediaScout\... folder to a brand-new, empty %LOCALAPPDATA%\E2e4\... one, with
    /// no canonical backup yet in place to seed from either, since that backup is itself only ever
    /// populated by a run that already has real settings to sync). SeedIfNeeded() falls back to
    /// scanning other %LOCALAPPDATA%\&lt;company&gt;\ folders for a leftover MediaScout_Url_* config
    /// when the canonical backup doesn't exist yet, so a future rename of this kind self-heals
    /// instead of silently orphaning every existing user's settings again.
    /// </summary>
    public static class SettingsBackupHelper
    {
        /// <summary>
        /// True if the most recent orphaned-config scan (<see cref="FindMostRecentOrphanedConfig"/>)
        /// hit a permissions/IO problem while enumerating a directory - meaning the scan may have
        /// missed a real settings backup rather than correctly finding none. Checked once by
        /// MediaScoutApp after the transcript exists, since this scan itself runs too early in
        /// startup to report anything.
        /// </summary>
        public static bool LastScanHadFailures { get; private set; }

        private static string CurrentVersionConfigPath =>
            ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;

        private static string CanonicalBackupPath =>
            Path.Combine(UserDataLocations.SettingsFolder, "user.config");

        /// <summary>
        /// The userSettings section name is generated from Settings.settings' GeneratedClassNamespace
        /// (tied to RootNamespace), not from AssemblyProduct/Company - unlike the Product-keyed
        /// %LOCALAPPDATA% folder path above, it changed when the MediaScoutGUI project was renamed to
        /// MediaScout. An on-disk user.config written before that rename still has the old element
        /// name, which ConfigurationManager rejects outright ("Unrecognized configuration section")
        /// since it's no longer declared by the now-renamed App.config - existing users need this
        /// renamed in place, not just seeded, since SeedIfNeeded() only acts on a missing file and the
        /// Product-keyed path means the file is never missing for this particular change.
        /// </summary>
        private const string LegacySettingsSectionName = "MediaScoutGUI.Properties.Settings";
        private const string CurrentSettingsSectionName = "MediaScout.Properties.Settings";

        /// <summary>
        /// MovieDirectoryNameFormat was renamed to MovieFolderNameFormat (2026-09-22, matching the
        /// "Folder" terminology used everywhere else in the app instead of "Directory"). A user.config
        /// written before that rename still has the old &lt;setting name="MovieDirectoryNameFormat"&gt;
        /// element, which LocalFileSettingsProvider silently ignores (it's no longer declared), so
        /// without this migration a user's custom movie folder-naming pattern would quietly revert to
        /// the new setting's default on first launch after upgrading.
        /// </summary>
        private const string LegacyMovieFolderNameFormatSettingName = "MovieDirectoryNameFormat";
        private const string CurrentMovieFolderNameFormatSettingName = "MovieFolderNameFormat";

        /// <summary>
        /// SeasonNumZeroPadding used to pad the season number in the season/special folder names as
        /// well as the file name. The folder names now have their own SeasonFolderNumZeroPadding, so
        /// an existing user.config that has only the old value seeds the new one from it, keeping
        /// every existing user's folder names unchanged.
        /// </summary>
        private const string SeasonFilePaddingSettingName = "SeasonNumZeroPadding";
        private const string SeasonFolderPaddingSettingName = "SeasonFolderNumZeroPadding";

        public static void SeedIfNeeded()
        {
            string currentPath = CurrentVersionConfigPath;
            string backupPath = CanonicalBackupPath;

            // Migrated independently of currentPath below, so the canonical backup doesn't keep
            // reseeding a *future* new-version folder with stale legacy names after currentPath has
            // already self-healed and stops matching them itself.
            if (File.Exists(backupPath))
            {
                MigrateLegacySettingsSectionName(backupPath);
                MigrateLegacySettingName(backupPath, LegacyMovieFolderNameFormatSettingName, CurrentMovieFolderNameFormatSettingName);
                SeedSettingFromOther(backupPath, SeasonFolderPaddingSettingName, SeasonFilePaddingSettingName);
            }

            if (File.Exists(currentPath))
            {
                bool sectionMigrated = MigrateLegacySettingsSectionName(currentPath);
                bool settingMigrated = MigrateLegacySettingName(currentPath, LegacyMovieFolderNameFormatSettingName, CurrentMovieFolderNameFormatSettingName);
                settingMigrated |= SeedSettingFromOther(currentPath, SeasonFolderPaddingSettingName, SeasonFilePaddingSettingName);
                if (sectionMigrated || settingMigrated)
                {
                    SyncToCanonicalBackup();
                }
                return;
            }

            string? sourcePath = File.Exists(backupPath) ? backupPath : FindMostRecentOrphanedConfig(currentPath);

            if (sourcePath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(currentPath)!);
                File.Copy(sourcePath, currentPath);
                MigrateLegacySettingsSectionName(currentPath);
                MigrateLegacySettingName(currentPath, LegacyMovieFolderNameFormatSettingName, CurrentMovieFolderNameFormatSettingName);
                SeedSettingFromOther(currentPath, SeasonFolderPaddingSettingName, SeasonFilePaddingSettingName);

                // Establish the canonical backup immediately rather than waiting for the next
                // explicit save/sync, so a crash before that point doesn't leave this rescue
                // undone for the next launch too.
                SyncToCanonicalBackup();
            }
        }

        private static bool MigrateLegacySettingsSectionName(string path)
        {
            string content = File.ReadAllText(path);
            if (!content.Contains(LegacySettingsSectionName))
            {
                return false;
            }

            AtomicFile.WriteAllText(path, content.Replace(LegacySettingsSectionName, CurrentSettingsSectionName));
            return true;
        }

        // General-purpose sibling to MigrateLegacySettingsSectionName for renaming a single <setting
        // name="..."> element in place - the <value> contents carry over untouched since only the
        // name attribute changes. Kept reusable (rather than a one-off bespoke method) since the
        // named-placeholders follow-up phase will likely need this same kind of migration again.
        private static bool MigrateLegacySettingName(string path, string legacyName, string currentName)
        {
            string content = File.ReadAllText(path);
            string legacyAttribute = $"name=\"{legacyName}\"";
            if (!content.Contains(legacyAttribute))
            {
                return false;
            }

            AtomicFile.WriteAllText(path, content.Replace(legacyAttribute, $"name=\"{currentName}\""));
            return true;
        }

        /// <summary>
        /// When a user.config has a value for <paramref name="sourceName"/> but none for the newly
        /// added <paramref name="newName"/>, adds <paramref name="newName"/> with a copy of that
        /// value, so a setting split in two starts out behaving exactly as before. Returns true if
        /// the file was changed.
        /// </summary>
        public static bool SeedSettingFromOther(string path, string newName, string sourceName)
        {
            try
            {
                System.Xml.Linq.XDocument document = System.Xml.Linq.XDocument.Load(path);
                System.Xml.Linq.XElement? section = document.Root?.Element("userSettings")?.Element(CurrentSettingsSectionName);
                if (section is null)
                {
                    return false;
                }

                System.Xml.Linq.XElement? source = null;
                foreach (System.Xml.Linq.XElement setting in section.Elements("setting"))
                {
                    string? name = (string?)setting.Attribute("name");
                    if (name == newName)
                    {
                        return false;
                    }

                    if (name == sourceName)
                    {
                        source = setting;
                    }
                }

                if (source is null)
                {
                    return false;
                }

                section.Add(new System.Xml.Linq.XElement("setting",
                    new System.Xml.Linq.XAttribute("name", newName),
                    new System.Xml.Linq.XAttribute("serializeAs", "String"),
                    new System.Xml.Linq.XElement("value", (string)source.Element("value")!)));
                document.Save(path);
                return true;
            }
            catch (Exception ex) when (ex is System.Xml.XmlException or IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        public static void SyncToCanonicalBackup()
        {
            string currentPath = CurrentVersionConfigPath;

            if (!File.Exists(currentPath))
            {
                return;
            }

            string backupPath = CanonicalBackupPath;
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
            File.Copy(currentPath, backupPath, overwrite: true);
        }

        private static bool IsReparsePoint(string directory)
        {
            try
            {
                return File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// Scans every %LOCALAPPDATA%\&lt;company&gt;\MediaScout_Url_*\&lt;version&gt;\user.config -
        /// across all company folders, not just the current AssemblyCompany's - for the most
        /// recently written one, excluding currentPath itself. "MediaScout_Url_" is derived from
        /// the assembly's own name (not AssemblyCompany/AssemblyProduct), so this pattern survives
        /// both company and version changes; only a change to the exe/assembly name itself would
        /// break it, which is a far rarer event than either of those.
        /// </summary>
        private static string? FindMostRecentOrphanedConfig(string currentPath)
        {
            LastScanHadFailures = false;

            // A UI-test run must never be seeded from the user's real settings (API keys included).
            if (UserDataLocations.TestRoot is not null)
            {
                return null;
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            string? bestPath = null;
            DateTime bestWriteTimeUtc = DateTime.MinValue;

            IEnumerable<string> companyDirectories;
            try
            {
                companyDirectories = Directory.EnumerateDirectories(localAppData);
            }
            catch (IOException)
            {
                LastScanHadFailures = true;
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                LastScanHadFailures = true;
                return null;
            }

            foreach (string companyDirectory in companyDirectories)
            {
                // %LOCALAPPDATA% holds legacy junctions ("Application Data", "History",
                // "Temporary Internet Files") that Windows denies access to by design. They
                // never contain settings, so skip them rather than report a scan failure.
                if (IsReparsePoint(companyDirectory))
                {
                    continue;
                }

                IEnumerable<string> productDirectories;
                try
                {
                    productDirectories = Directory.EnumerateDirectories(companyDirectory, "MediaScout_Url_*");
                }
                catch (IOException)
                {
                    LastScanHadFailures = true;
                    continue;
                }
                catch (UnauthorizedAccessException)
                {
                    LastScanHadFailures = true;
                    continue;
                }

                foreach (string productDirectory in productDirectories)
                {
                    IEnumerable<string> versionDirectories;
                    try
                    {
                        versionDirectories = Directory.EnumerateDirectories(productDirectory);
                    }
                    catch (IOException)
                    {
                        LastScanHadFailures = true;
                        continue;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        LastScanHadFailures = true;
                        continue;
                    }

                    foreach (string versionDirectory in versionDirectories)
                    {
                        string candidatePath = Path.Combine(versionDirectory, "user.config");

                        if (!File.Exists(candidatePath) || string.Equals(candidatePath, currentPath, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        DateTime writeTimeUtc = File.GetLastWriteTimeUtc(candidatePath);
                        if (writeTimeUtc > bestWriteTimeUtc)
                        {
                            bestWriteTimeUtc = writeTimeUtc;
                            bestPath = candidatePath;
                        }
                    }
                }
            }

            return bestPath;
        }
    }
}
