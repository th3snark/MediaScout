using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class SubtitleSelectionDialog : Window
    {
        private readonly SubtitleSelectionViewModel _viewModel;

        public SubtitleSelectionDialog(string itemName, IEnumerable<Subtitle> results)
        {
            InitializeComponent();

            _viewModel = new SubtitleSelectionViewModel(itemName, results);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
        }

        public Subtitle? Selected => _viewModel.Selected;

        private void HandleLinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Helpers.WebLinkHelper.OpenUrl(e.Uri.ToString());
            e.Handled = true;
        }

        private void dgResults_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.SelectCommand.CanExecute(null))
            {
                _viewModel.SelectCommand.Execute(null);
            }
        }
    }
}
