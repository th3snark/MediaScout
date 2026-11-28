using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Helpers;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Names (and describes) a preset about to be saved, refusing a blank or reserved name and asking before replacing one.</summary>
    public sealed partial class SavePresetAsViewModel : DialogViewModel
    {
        private readonly IReadOnlyList<string> _existingFileNames;
        private readonly Func<string, bool> _confirmOverwrite;

        /// <param name="existingFileNames">The file names of the presets that already exist.</param>
        /// <param name="confirmOverwrite">Asks whether to replace the named preset; given the name the user typed.</param>
        /// <param name="initialName">What the name box starts with (the preset being saved from), or empty.</param>
        /// <param name="initialDescription">What the description box starts with, or empty.</param>
        /// <param name="note">A line shown above the boxes saying why a new preset is being made, or empty.</param>
        public SavePresetAsViewModel(IReadOnlyList<string>? existingFileNames, Func<string, bool> confirmOverwrite,
            string initialName = "", string initialDescription = "", string note = "")
        {
            _existingFileNames = existingFileNames ?? [];
            _confirmOverwrite = confirmOverwrite;
            Name = initialName;
            Description = initialDescription;
            Note = note;
        }

        [ObservableProperty]
        public partial string Name { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string Description { get; set; } = string.Empty;

        /// <summary>Why a new preset is being made (for example that a built-in one cannot be overwritten); empty when there is nothing to say.</summary>
        public string Note { get; }

        public bool HasNote => !string.IsNullOrEmpty(Note);

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasValidationMessage))]
        public partial string? ValidationMessage { get; set; }

        public bool HasValidationMessage => !string.IsNullOrEmpty(ValidationMessage);

        /// <summary>What was saved: the trimmed name, and the description as typed. Only set after a successful save.</summary>
        public string? PresetName { get; private set; }

        public string? PresetDescription { get; private set; }

        [RelayCommand]
        private void Save()
        {
            string name = Name.Trim();
            if (string.IsNullOrEmpty(name))
            {
                ValidationMessage = "Enter a name for the preset.";
                return;
            }

            if (PresetHelper.IsReservedName(name))
            {
                ValidationMessage = $"\"{name}\" is reserved for one of MediaScout's built-in presets. Choose a different name.";
                return;
            }

            string candidateFileName = PresetHelper.SanitizeToFileName(name);
            bool collides = _existingFileNames.Any(f => string.Equals(f, candidateFileName, StringComparison.OrdinalIgnoreCase));
            if (collides && !_confirmOverwrite(name))
            {
                return;
            }

            PresetName = name;
            PresetDescription = Description;
            Close(true);
        }
    }
}
