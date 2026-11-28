using System;
using CommunityToolkit.Mvvm.Messaging;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Transcript panel: where the Transcript is docked and what format Copy and Save export.</summary>
    public sealed class TranscriptSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsHost _host;

        public TranscriptSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsHost host)
            : base(store, messenger)
        {
            _host = host;
        }

        /// <summary>The <see cref="TranscriptDockMode"/> name, e.g. "Left" or "Floating".</summary>
        public string TranscriptDockMode
        {
            get => Get<string>();
            set
            {
                if (Enum.TryParse(value, out Enums.TranscriptDockMode mode) && Set(value))
                {
                    _host.ApplyTranscriptDockModeFromSettings(mode); // moves the live Transcript straight away
                }
            }
        }

        /// <summary>The <see cref="TranscriptExportFormat"/> name, "TabDelimited" or "Json"; only read when Copy or Save actually run.</summary>
        public string TranscriptExportFormat
        {
            get => Get<string>();
            set
            {
                if (!string.IsNullOrEmpty(value))
                {
                    Set(value);
                }
            }
        }
    }
}
