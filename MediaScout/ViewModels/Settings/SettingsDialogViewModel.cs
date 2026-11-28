using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.Messaging;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Settings dialog as a whole: the panels, how they affect each other, and what happens on Reset and on closing.</summary>
    public sealed class SettingsDialogViewModel
    {
        private readonly ISettingsStore _store;
        private readonly ISettingsHost _host;
        private readonly Action _syncBackup;

        /// <param name="syncBackup">Copies the settings to the backup that survives an update; run when a preset is loaded and when the dialog closes.</param>
        public SettingsDialogViewModel(
            ISettingsStore store, IMessenger messenger, ISettingsHost host, ISettingsInteraction interaction,
            IServiceCredentialTester credentialTester, IPresetService presets, Action syncBackup)
        {
            _store = store;
            _host = host;
            _syncBackup = syncBackup;

            General = new GeneralSettingsViewModel(store, messenger, host, interaction);
            Metadata = new MetadataSettingsViewModel(store, messenger);
            Transcript = new TranscriptSettingsViewModel(store, messenger, host);
            Movies = new MoviesSettingsViewModel(store, messenger, interaction);
            TVShows = new TVShowsSettingsViewModel(store, messenger, interaction);
            FolderMonitoring = new FolderMonitoringSettingsViewModel(store, messenger, interaction);
            Subtitles = new SubtitlesSettingsViewModel(store, messenger, interaction);
            Cache = new CacheSettingsViewModel(store, messenger, host, interaction);
            ServiceAuthentication = new ServiceAuthenticationSettingsViewModel(store, messenger, interaction, credentialTester);
            Presets = new PresetsSettingsViewModel(store, messenger, interaction, presets, syncBackup);

            General.SilentModeChanged += (_, silent) => Metadata.ApplySilentModeCascade(silent);
            General.ResetRequested += (_, _) => Reset();
            Presets.PresetLoaded += (_, _) =>
            {
                ReloadAll();
                _host.InitializeBusinessStateFromSettings();
                _host.ApplyDisplaySettingsFromSettings();
            };
        }

        public GeneralSettingsViewModel General { get; }

        public MetadataSettingsViewModel Metadata { get; }

        public TranscriptSettingsViewModel Transcript { get; }

        public MoviesSettingsViewModel Movies { get; }

        public TVShowsSettingsViewModel TVShows { get; }

        public FolderMonitoringSettingsViewModel FolderMonitoring { get; }

        public SubtitlesSettingsViewModel Subtitles { get; }

        public CacheSettingsViewModel Cache { get; }

        public ServiceAuthenticationSettingsViewModel ServiceAuthentication { get; }

        public PresetsSettingsViewModel Presets { get; }

        /// <summary>Every panel, in tab order.</summary>
        public IReadOnlyList<SettingsPanelViewModel> Panels => [General, Metadata, Movies, TVShows, FolderMonitoring, ServiceAuthentication, Subtitles, Cache, Transcript, Presets];

        /// <summary>Puts every setting back to its default, shows the defaults and has the running session pick them up.</summary>
        public void Reset()
        {
            _store.Reset();
            ReloadAll();
            _host.InitializeBusinessStateFromSettings();
            _host.ApplyDisplaySettingsFromSettings();
        }

        /// <summary>Shows the saved values on every panel again, after settings were changed from outside the panels.</summary>
        public void ReloadAll()
        {
            foreach (SettingsPanelViewModel panel in Panels)
            {
                panel.Reload();
            }
        }

        /// <summary>Saves anything still being typed, then backs the settings up.</summary>
        public void Closing()
        {
            foreach (SettingsPanelViewModel panel in Panels)
            {
                panel.CommitPending();
            }

            // Every field live-saves to this version's user.config as it changes, but the backup that survives an update only needs to
            // catch up once, when the user is done editing - otherwise a version bump before the next graceful exit would seed the new
            // version from a stale backup and silently revert whatever was changed here.
            _syncBackup();
        }
    }
}
