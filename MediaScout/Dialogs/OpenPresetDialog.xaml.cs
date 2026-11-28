using System.Collections.Generic;
using System.Windows;
using MediaScout.Models;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    /// <summary>Picks a saved preset to open (File > Open).</summary>
    public partial class OpenPresetDialog : Window
    {
        private readonly OpenPresetViewModel _viewModel;

        public OpenPresetDialog(IReadOnlyList<Preset> presets, Preset? current)
        {
            InitializeComponent();

            _viewModel = new OpenPresetViewModel(presets, current);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
        }

        public Preset? ChosenPreset => _viewModel.ChosenPreset;
    }
}
