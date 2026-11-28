using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Models;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The active preset and whether the live settings still match it, for the title bar and the Presets panel.</summary>
    /// <param name="Preset">The preset in force, or null when the settings are not saved as one.</param>
    /// <param name="ChangedSettings">The names of the settings that differ from <paramref name="Preset"/>.</param>
    public sealed record PresetStatus(Preset? Preset, IReadOnlyList<string> ChangedSettings)
    {
        public bool IsModified => Preset is not null && ChangedSettings.Count > 0;
    }

    /// <summary>
    /// Opening, saving and saving-as of presets, shared by the Presets tab of the Settings dialog and the File menu, so both do
    /// exactly the same. The "active" preset is the one last opened or saved (kept across sessions in a saved setting), and every
    /// question about it (is it still matching? what changed?) is answered from the live settings on demand, so any number of
    /// instances agree without sharing anything but that setting.
    /// </summary>
    public sealed class PresetWorkflow
    {
        /// <summary>The saved setting that holds the file name of the current preset.</summary>
        public const string CurrentPresetSetting = "CurrentPresetFileName";

        /// <summary>The saved setting that says whether Save asks before replacing a preset ("Don't ask again" clears it).</summary>
        public const string ConfirmSaveSetting = "ConfirmPresetSave";

        private readonly ISettingsStore _store;
        private readonly ISettingsInteraction _interaction;
        private readonly IPresetService _presets;
        private readonly Action _syncBackup;
        private readonly IMessenger? _messenger;

        /// <param name="syncBackup">Copies the settings to the backup that survives an update; run after a preset is opened.</param>
        /// <param name="messenger">Told (with <see cref="ActivePresetChangedMessage"/>) whenever the active preset changes; may be null.</param>
        public PresetWorkflow(ISettingsStore store, ISettingsInteraction interaction, IPresetService presets, Action syncBackup, IMessenger? messenger = null)
        {
            _store = store;
            _interaction = interaction;
            _presets = presets;
            _syncBackup = syncBackup;
            _messenger = messenger;
        }

        /// <summary>Raised after a preset has been opened into the live settings, so the running session and every panel can pick them up.</summary>
        public event EventHandler? PresetOpened;

        /// <summary>
        /// The active preset: the one last opened or saved, or (when none is remembered, or its file is gone) a built-in one the
        /// live settings exactly match, as on a fresh install or after Reset. Null when the settings are not saved as a preset.
        /// </summary>
        public Preset? Current => Resolve(_presets.List());

        /// <summary>The active preset and what, if anything, has been changed since it was saved or opened.</summary>
        public PresetStatus Status
        {
            get
            {
                Preset? current = Current;
                return current is null
                    ? new PresetStatus(null, [])
                    : new PresetStatus(current, PresetHelper.Differences(current.Settings, _presets.CaptureCurrentSettings()));
            }
        }

        /// <summary>Tells the title bar and the Presets panel to look at the active preset again.</summary>
        public void NotifyChanged() => _messenger?.Send(new ActivePresetChangedMessage());

        /// <summary>
        /// Asks, then makes the preset's values the live settings. False when the user said no. If the settings were changed since the
        /// active preset was saved, offers to save them first; with no active preset, warns that the current settings are replaced.
        /// </summary>
        public bool Open(Preset preset)
        {
            if (!ConfirmLeavingCurrentSettings($"open \"{preset.Name}\"", preset))
            {
                return false;
            }

            _presets.ApplyToLiveSettings(preset.Settings);
            _store.Set(CurrentPresetSetting, preset.FileName);
            _store.Save();
            _syncBackup();

            PresetOpened?.Invoke(this, EventArgs.Empty);
            NotifyChanged();
            return true;
        }

        /// <summary>
        /// Saves the current settings into <paramref name="target"/>, keeping its name and description, after saying which preset
        /// (and what it is for) is about to be replaced, unless that question was turned off. A built-in preset (which MediaScout rewrites on an update), or no preset at
        /// all, is a Save As instead. Returns the preset saved, or null if cancelled.
        /// </summary>
        /// <param name="confirm">False when the user has just agreed to the save (offered while leaving the settings).</param>
        public Preset? Save(Preset? target, bool confirm = true)
        {
            if (target is null || target.IsBuiltIn)
            {
                return SaveAs(target);
            }

            IReadOnlyList<string> changed = PresetHelper.Differences(target.Settings, _presets.CaptureCurrentSettings());
            if (changed.Count == 0 && confirm)
            {
                _interaction.Inform($"Nothing to save: your settings are the same as the preset \"{target.Name}\".", MessageCaptions.Presets);
                return target;
            }

            // Unset counts as on, the setting's default.
            if (confirm && _store.Get<bool?>(ConfirmSaveSetting) != false)
            {
                (bool yes, bool dontAskAgain) = _interaction.ConfirmWithDontAskAgain(DescribeUpdate(target, changed), MessageCaptions.Presets, MessageBoxImage.Question);
                if (!yes)
                {
                    return null;
                }

                if (dontAskAgain)
                {
                    _store.Set(ConfirmSaveSetting, false);
                    _store.Save();
                }
            }

            Preset updated = new()
            {
                Name = target.Name,
                Description = target.Description,
                Settings = _presets.CaptureCurrentSettings(),
            };
            _presets.Save(updated);
            Remember(updated);
            return updated;
        }

        /// <summary>
        /// Asks for a name and description, then saves the current settings as that preset. The boxes start from <paramref name="basis"/>
        /// (the active preset): a custom one offers its own name and description; a built-in one, which cannot be overwritten, offers a
        /// copy's name with its description; with none, a plain starting name.
        /// </summary>
        public Preset? SaveAs(Preset? basis)
        {
            List<string> existingFileNames = [.. _presets.List().Select(p => p.FileName)];

            string initialName;
            string initialDescription = basis?.Description ?? string.Empty;
            string note;
            if (basis is null)
            {
                initialName = FreeName("My Settings", existingFileNames);
                note = "These settings are not saved as a preset yet. Give them a name to keep them.";
            }
            else if (basis.IsBuiltIn)
            {
                initialName = FreeName($"{basis.Name} (copy)", existingFileNames);
                note = $"\"{basis.Name}\" is built in and cannot be overwritten, so your settings are saved as a new preset.";
            }
            else
            {
                initialName = basis.Name;
                note = string.Empty;
            }

            (string Name, string Description)? answer = _interaction.PromptForPresetName(existingFileNames, initialName, initialDescription, note);
            if (answer is not { } named)
            {
                return null;
            }

            Preset preset = new()
            {
                Name = named.Name,
                Description = named.Description,
                Settings = _presets.CaptureCurrentSettings(),
            };
            _presets.Save(preset);
            Remember(preset);
            return preset;
        }

        /// <summary>Lets the user pick a preset (File > Open), then opens it. False when cancelled or declined.</summary>
        public bool ChooseAndOpen()
        {
            Preset? chosen = _interaction.ChoosePreset(_presets.List(), Current);
            return chosen is not null && Open(chosen);
        }

        /// <summary>
        /// Before something replaces the live settings: true to go ahead. With changes made since the active preset was saved, asks
        /// whether to save them first (saving can itself be cancelled); with an unchanged preset, does not ask; with no active preset
        /// there is nothing to compare, so warns that the settings are replaced.
        /// </summary>
        /// <param name="action">What is about to happen, worded to follow "before you" (for example "open \"Full Automation\"").</param>
        /// <param name="opening">The preset about to be opened, when that is the action (it is described in the warning).</param>
        public bool ConfirmLeavingCurrentSettings(string action, Preset? opening = null)
        {
            PresetStatus status = Status;
            if (status.Preset is null)
            {
                return _interaction.Confirm(
                    (opening is null ? "This" : $"Opening \"{opening.Name}\"{DescriptionSuffix(opening)}") +
                    " will overwrite your current rename/move rules, filename formats, image-download options, and other " +
                    "MediaScout behavior settings, which are not saved as a preset. This cannot be undone.\n\nContinue?",
                    MessageCaptions.Presets, MessageBoxImage.Exclamation);
            }

            if (!status.IsModified)
            {
                return true;
            }

            switch (_interaction.AskUnsavedChanges(status.Preset.Name, status.ChangedSettings, action))
            {
                case UnsavedChangesChoice.Save:
                    return Save(status.Preset, confirm: false) is not null;
                case UnsavedChangesChoice.Discard:
                    return true;
                default:
                    return false;
            }
        }

        // The save wrote the file, so the name it was given is the file to find again.
        private void Remember(Preset saved)
        {
            _store.Set(CurrentPresetSetting, saved.FileName);
            _store.Save();
            NotifyChanged();
        }

        private Preset? Resolve(IReadOnlyList<Preset> all)
        {
            string? fileName = _store.Get<string?>(CurrentPresetSetting);
            if (!string.IsNullOrEmpty(fileName)
                && all.FirstOrDefault(p => string.Equals(p.FileName, fileName, StringComparison.OrdinalIgnoreCase)) is { } remembered)
            {
                return remembered;
            }

            Dictionary<string, object> live = _presets.CaptureCurrentSettings();
            return all.FirstOrDefault(p => p.IsBuiltIn && PresetHelper.Differences(p.Settings, live).Count == 0);
        }

        private static string DescribeUpdate(Preset target, IReadOnlyList<string> changed)
        {
            string shown = string.Join(", ", changed.Take(6)) + (changed.Count > 6 ? $" and {changed.Count - 6} more" : string.Empty);
            return $"Replace the preset \"{target.Name}\"{DescriptionSuffix(target)} with your current settings?\n\n" +
                   $"{changed.Count} setting{(changed.Count == 1 ? " differs" : "s differ")}: {shown}.";
        }

        private static string DescriptionSuffix(Preset preset) =>
            string.IsNullOrWhiteSpace(preset.Description) ? string.Empty : $" ({preset.Description.Trim()})";

        // "<name>", or "<name> 2", "<name> 3"... when a preset of that name already exists.
        private static string FreeName(string name, IReadOnlyList<string> existingFileNames)
        {
            string candidate = name;
            for (int n = 2; existingFileNames.Contains(PresetHelper.SanitizeToFileName(candidate), StringComparer.OrdinalIgnoreCase); n++)
            {
                candidate = $"{name} {n}";
            }

            return candidate;
        }
    }
}
