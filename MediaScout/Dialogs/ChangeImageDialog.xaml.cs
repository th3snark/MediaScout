using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using MediaScout.Services;
using MediaScout.ViewModels.Dialogs;
using Microsoft.Win32;

namespace MediaScout
{
    /// <summary>Choose a poster or backdrop; the choosing lives in <see cref="ChangeImageViewModel"/>, which is the dialog's DataContext.</summary>
    public partial class ChangeImageDialog : Window
    {
        private readonly ChangeImageViewModel _viewModel;
        private readonly CancellationTokenSource _closing = new();

        public ChangeImageDialog(string directory, string id, bool isMovie, int seasonNumber, bool isPosterDialog, IPosterListService posterList, IDialogService dialogService)
        {
            InitializeComponent();

            _viewModel = new ChangeImageViewModel(
                directory, id, isMovie, seasonNumber, isPosterDialog, posterList,
                question => AppMessageBox.Show(this, question, MessageCaptions.DeleteImage, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes,
                dialogService.ShowError,
                PickImageFiles);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;

            if (isPosterDialog)
            {
                Title = DialogNames.ChangePosterTitle;
                lstPosters.ItemTemplate = (DataTemplate)Resources["dtPosters"];
                lstLocalPosters.ItemTemplate = (DataTemplate)Resources["dtPosters"];
            }
            else
            {
                Title = DialogNames.ChangeBackdropTitle;
                System.Windows.Automation.AutomationProperties.SetAutomationId(this, DialogNames.ChangeBackdropId);
                lstPosters.ItemTemplate = (DataTemplate)Resources["dtBackdrops"];
                lstLocalPosters.ItemTemplate = (DataTemplate)Resources["dtBackdrops"];
            }
        }

        /// <summary>What the caller is told: the kind of choice made, or Cancel.</summary>
        public ImageWindowDecisionbType Decision => _viewModel.Decision;

        public PosterXML? SelectedPosterXML => _viewModel.ChosenRemote;

        public Poster? SelectedPoster => _viewModel.ChosenLocal;

        private IReadOnlyList<string>? PickImageFiles()
        {
            OpenFileDialog openFileDialog = new()
            {
                CheckFileExists = true,
                CheckPathExists = true,
                Filter = "Image Files|*.jpg;*.tbn"
            };
            return openFileDialog.ShowDialog(this) == true ? openFileDialog.FileNames : null;
        }

        private void btnAddPoster_Click(object sender, RoutedEventArgs e) => _viewModel.AddLocalCommand.Execute(null);

        private void btnDeleteAllPosters_Click(object sender, RoutedEventArgs e) => _viewModel.DeleteAllLocalCommand.Execute(null);

        private void btnDeletePoster_Click(object sender, RoutedEventArgs e) => _viewModel.DeleteSelectedLocalCommand.Execute(null);

        // A double-click on an image chooses it, as the Select button does.
        private void Gallery_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.ChooseCommand.CanExecute(null))
            {
                _viewModel.ChooseCommand.Execute(null);
            }
        }

        private void HandleLinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            WebLinkHelper.OpenUrl(e.Uri.ToString());
            e.Handled = true;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Helpers.WindowPlacementHelper.KeepOnScreen(this);
            await _viewModel.LoadAsync(_closing.Token);
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _closing.Cancel();
            _viewModel.LocalImages.Clear();
        }
    }
}
