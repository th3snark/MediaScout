using System;
using System.IO;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Where the app keeps its per-user data under %APPDATA%\MediaScout, with a separate "-Dev" copy of the
    /// folders that hold the user's own data whenever the app is not running as an installed (Velopack) copy.
    ///
    /// A development build (run from the repo's bin folder) and the installed app are otherwise the same
    /// program writing to the same places: the settings backup in particular is what a new version seeds
    /// itself from, so a settings change made while testing a dev build would leak into the installed
    /// app's next update. Settings, Logs and Presets are therefore split; Cache (TMDB/TVDB JSON) and Tools
    /// (the downloaded ffmpeg) stay shared on purpose, as sharing them only saves work.
    /// </summary>
    public static class UserDataLocations
    {
        private const string DevelopmentSuffix = "-Dev";

        private static readonly Lazy<bool> IsDevelopmentBuildValue = new(DetectDevelopmentBuild);

        /// <summary>
        /// True when this process is not an installed Velopack copy (a build run from the repo, a portable
        /// copy). If detection itself fails it reports false, i.e. the pre-existing shared locations, so an
        /// installed user can never be moved onto an empty "-Dev" folder by a detection hiccup.
        /// </summary>
        public static bool IsDevelopmentBuild => IsDevelopmentBuildValue.Value;

        /// <summary>
        /// Name of the environment variable that moves every per-user data folder under a scratch root. Only
        /// the UI smoke tests (MediaScout.UiTests) set it, so a launched test copy cannot read or write the
        /// user's real settings, logs, presets, cache or tools. It also gives that copy its own single-instance
        /// and pipe names so it neither hands off to nor disturbs a running real MediaScout.
        /// </summary>
        public const string TestRootVariable = "MEDIASCOUT_TEST_ROOT";

        /// <summary>The scratch root from <see cref="TestRootVariable"/>, or null for a normal run.</summary>
        public static string? TestRoot
        {
            get
            {
                string? root = Environment.GetEnvironmentVariable(TestRootVariable);
                return string.IsNullOrWhiteSpace(root) ? null : root;
            }
        }

        /// <summary>Appended to the single-instance mutex and pipe names; empty outside a test run, and in one a short hash of the scratch root so two scratch copies can run side by side.</summary>
        public static string InstanceSuffix => TestRoot is null ? string.Empty : "-UiTest-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(TestRoot)), 0, 4);

        public static string SettingsFolder => Resolve("Settings", IsDevelopmentBuild);

        public static string LogsFolder => Resolve("Logs", IsDevelopmentBuild);

        public static string PresetsFolder => Resolve("Presets", IsDevelopmentBuild);

        public static string SessionFolder => Resolve("Session", IsDevelopmentBuild);

        // Shared between dev and installed builds on purpose (see the class comment), so no "-Dev" split.
        public static string CacheFolder => Resolve("Cache", false);

        public static string ToolsFolder => Resolve("Tools", false);

        public static string Resolve(string folderName, bool isDevelopmentBuild) =>
            TestRoot is { } testRoot
                ? Path.Combine(testRoot, folderName)
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MediaScout",
                    isDevelopmentBuild ? folderName + DevelopmentSuffix : folderName);

        // Relies on VelopackApp.Build().Run() having already run (it is the first line of
        // SingleInstanceManager.Main), which is what gives UpdateManager its locator; without one, as in a
        // plain test host, constructing it throws and this falls back to the shared locations.
        private static bool DetectDevelopmentBuild()
        {
            try
            {
                return !UpdateHelper.CreateUpdateManager().IsInstalled;
            }
            catch
            {
                return false;
            }
        }
    }
}
