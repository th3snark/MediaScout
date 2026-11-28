using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Models;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Presets panel: shows the preset in force, and lets the user open a saved set of behaviour settings, save the current ones as a preset, delete one, or restore the built-in ones.</summary>
    public sealed partial class PresetsSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsInteraction _interaction;
        private readonly IPresetService _presets;
        private readonly PresetWorkflow _workflow;

        /// <param name="syncBackup">Copies the settings to the backup that survives an update; run after a preset is loaded.</param>
        public PresetsSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction, IPresetService presets, Action syncBackup)
            : base(store, messenger)
        {
            _interaction = interaction;
            _presets = presets;
            _workflow = new PresetWorkflow(store, interaction, presets, syncBackup, messenger);
            _workflow.PresetOpened += (_, _) => PresetLoaded?.Invoke(this, EventArgs.Empty);
            RefreshList(keepSelectedName: _workflow.Current?.Name);
            messenger.Register<PresetsSettingsViewModel, ActivePresetChangedMessage>(this, (r, _) => r.RefreshStatus());
        }

        /// <summary>Raised after a preset has been loaded into the live settings, so every panel can show them.</summary>
        public event EventHandler? PresetLoaded;

        public ObservableCollection<Preset> Presets { get; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Description))]
        [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
        [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
        public partial Preset? SelectedPreset { get; set; }

        public string Description => SelectedPreset?.Description ?? string.Empty;

        /// <summary>The preset in force: its name, a "(modified)" note when the settings have been changed since, or that they are not saved as a preset.</summary>
        public string ActivePresetHeading
        {
            get
            {
                PresetStatus status = _workflow.Status;
                if (status.Preset is null)
                {
                    return "Unsaved custom settings";
                }

                return status.IsModified ? $"{status.Preset.DisplayLabel} (modified)" : status.Preset.DisplayLabel;
            }
        }

        /// <summary>What the active preset is for, plus what has been changed since it was saved; or how to keep unsaved settings.</summary>
        public string ActivePresetDetail
        {
            get
            {
                PresetStatus status = _workflow.Status;
                if (status.Preset is null)
                {
                    return "Your settings do not match any saved preset. Use Save As to keep them.";
                }

                string text = status.Preset.Description;
                if (status.IsModified)
                {
                    string shown = string.Join(", ", status.ChangedSettings.Take(8)) + (status.ChangedSettings.Count > 8 ? $" and {status.ChangedSettings.Count - 8} more" : string.Empty);
                    text += (text.Length > 0 ? "\n\n" : string.Empty) + $"Changed since it was saved: {shown}. Save updates the preset; Open discards the changes.";
                }

                return text;
            }
        }

        /// <summary>Shows the active preset again (it, or whether it still matches the settings, may have changed).</summary>
        public void RefreshStatus()
        {
            OnPropertyChanged(nameof(ActivePresetHeading));
            OnPropertyChanged(nameof(ActivePresetDetail));
        }

        /// <summary>Save asks before it replaces the current preset; ticking "Don't ask again" in that question turns this off.</summary>
        public bool ConfirmPresetSave
        {
            get => Store.Get<bool?>(PresetWorkflow.ConfirmSaveSetting) != false;
            set => Set(value);
        }

        [RelayCommand(CanExecute = nameof(CanOpen))]
        private void Open()
        {
            if (SelectedPreset is Preset selected)
            {
                _workflow.Open(selected);
            }
        }

        private bool CanOpen() => SelectedPreset is not null;

        // Saves the current settings back into the preset in force (not whichever one is being browsed), so a preset can be tuned a
        // little at a time. A built-in preset is rewritten on every update, so for one (or none) this is a Save As instead.
        [RelayCommand]
        private void Save()
        {
            if (_workflow.Save(_workflow.Current) is Preset saved)
            {
                RefreshList(keepSelectedName: saved.Name);
            }

            OnPropertyChanged(nameof(ConfirmPresetSave)); // "Don't ask again" may have just turned it off
        }

        [RelayCommand]
        private void SaveAs()
        {
            if (_workflow.SaveAs(_workflow.Current) is Preset saved)
            {
                RefreshList(keepSelectedName: saved.Name);
            }
        }

        [RelayCommand(CanExecute = nameof(CanDelete))]
        private void Delete()
        {
            if (SelectedPreset is not Preset selected || selected.IsDefault)
            {
                return;
            }

            if (!_interaction.Confirm($"Delete preset \"{selected.Name}\"?", MessageCaptions.Presets, MessageBoxImage.Exclamation))
            {
                return;
            }

            _presets.Delete(selected.FileName);
            RefreshList(keepSelectedName: null);
            _workflow.NotifyChanged();
        }

        // The built-in default cannot be deleted.
        private bool CanDelete() => SelectedPreset is { IsDefault: false };

        [RelayCommand]
        private void OpenFolder() => _interaction.OpenFolder(_presets.EnsurePresetsFolder());

        [RelayCommand]
        private void RestoreBuiltInPresets()
        {
            string builtInPresetNames = string.Join(", ", _presets.BuiltInPresetNames);

            bool confirmed = _interaction.Confirm(
                $"This will recreate MediaScout's built-in presets ({builtInPresetNames}) with their " +
                "original settings.\n\nIf you've renamed, edited, or deleted any of them - or if one was " +
                "changed or removed outside MediaScout - those changes will be lost: any preset currently " +
                "using one of those names will be overwritten.\n\nContinue?",
                MessageCaptions.Presets, MessageBoxImage.Exclamation);
            if (!confirmed)
            {
                return;
            }

            _presets.RestoreBuiltInPresets();
            RefreshList(keepSelectedName: null);
            _workflow.NotifyChanged();
        }

        // Shows the presets again after the list may have changed, keeping the chosen one selected when it is still there.
        protected override void Reloaded()
        {
            RefreshList(SelectedPreset?.Name ?? _workflow.Current?.Name);
            RefreshStatus();
        }

        private void RefreshList(string? keepSelectedName)
        {
            IReadOnlyList<Preset> presets = _presets.List();
            Presets.Clear();
            foreach (Preset preset in presets)
            {
                Presets.Add(preset);
            }

            SelectedPreset = (keepSelectedName != null
                ? presets.FirstOrDefault(p => string.Equals(p.Name, keepSelectedName, StringComparison.OrdinalIgnoreCase))
                : null) ?? presets.FirstOrDefault();
        }
    }
}
