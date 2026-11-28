using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Models;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Lets the user pick which saved preset to open, showing what the highlighted one does.</summary>
    public sealed partial class OpenPresetViewModel : DialogViewModel
    {
        public OpenPresetViewModel(IReadOnlyList<Preset> presets, Preset? current)
        {
            foreach (Preset preset in presets)
            {
                Presets.Add(preset);
            }

            // Matched by file name: the list and the current preset are each read from disk, so they are separate objects.
            SelectedPreset = Presets.FirstOrDefault(p => current is not null && string.Equals(p.FileName, current.FileName, StringComparison.OrdinalIgnoreCase))
                ?? (Presets.Count > 0 ? Presets[0] : null);
        }

        public ObservableCollection<Preset> Presets { get; } = [];

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Description))]
        [NotifyCanExecuteChangedFor(nameof(OpenCommand))]
        public partial Preset? SelectedPreset { get; set; }

        public string Description => SelectedPreset?.Description ?? string.Empty;

        /// <summary>The preset picked. Only set once Open has been pressed.</summary>
        public Preset? ChosenPreset { get; private set; }

        [RelayCommand(CanExecute = nameof(CanOpen))]
        private void Open()
        {
            ChosenPreset = SelectedPreset;
            Close(true);
        }

        private bool CanOpen() => SelectedPreset is not null;
    }
}
