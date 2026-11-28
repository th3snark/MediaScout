using MediaScout.Enums;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>What the Settings dialog asks of the main window: a few settings take effect in the running session as soon as they change.</summary>
    public interface ISettingsHost
    {
        /// <summary>Where the cache lives, shown on the Cache panel.</summary>
        string CacheDirectory { get; }

        void ApplyAppFontSizeFromSettings(double fontSize);

        void ApplyTranscriptDockModeFromSettings(TranscriptDockMode mode);

        /// <summary>Re-reads the settings that drive the running session, after a Reset or a preset was loaded.</summary>
        void InitializeBusinessStateFromSettings();

        /// <summary>Applies the saved font size and Transcript dock mode to the running session, after a Reset or a preset was loaded.</summary>
        void ApplyDisplaySettingsFromSettings();

        void EmptyCache();

        void OpenCacheFolder();
    }
}
