using System.Collections.Generic;
using System.Windows;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class SavePresetAsDialog : Window
    {
        private readonly SavePresetAsViewModel _viewModel;

        public SavePresetAsDialog(IReadOnlyList<string> existingFileNames, string initialName = "", string initialDescription = "", string note = "")
        {
            InitializeComponent();

            _viewModel = new SavePresetAsViewModel(existingFileNames, name =>
                Helpers.AppMessageBox.Show(this, $"A preset named \"{name}\" already exists. Overwrite it?",
                    Helpers.MessageCaptions.Presets, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) == MessageBoxResult.Yes,
                initialName, initialDescription, note);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
        }

        public string? PresetName => _viewModel.PresetName;

        public string? PresetDescription => _viewModel.PresetDescription;
    }
}
