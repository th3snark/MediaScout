using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models.XML;
using MediaScout.Services;
using MediaScout.ViewModels.Dialogs;
using Microsoft.Win32;

namespace MediaScout
{
    /// <summary>Choose a picture of a cast or crew member; the choosing lives in <see cref="ChangePersonImageViewModel"/>, which is the dialog's DataContext.</summary>
    public partial class ChangePersonImageDialog : Window
    {
        private readonly ChangePersonImageViewModel _viewModel;
        private readonly CancellationTokenSource _closing = new();

        public ChangePersonImageDialog(string id, string? actorsName, string? actorsID, bool isMovieActor, ITMDBMetadataService tmdbService, ITVDBMetadataService tvdbService, IDialogService dialogService)
        {
            InitializeComponent();

            _viewModel = new ChangePersonImageViewModel(
                id, actorsName, actorsID, isMovieActor, tmdbService, tvdbService,
                question => AppMessageBox.Show(this, question, MessageCaptions.DeleteImage, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes,
                dialogService.ShowError,
                PickImageFiles);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
            Title = DialogNames.ChangePersonImageTitle;
            if (_viewModel.DownloadAllToolTip is string explanation)
            {
                btnDownloadAll.ToolTip = explanation;
            }
        }

        public ImageWindowDecisionbType Decision => _viewModel.Decision;

        public PosterXML? SelectedPosterXML => _viewModel.ChosenRemote;

        public Poster? SelectedPoster => _viewModel.ChosenLocal;

        public PersonXML? SelectedActor => _viewModel.SelectedActor;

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

        private void HandleLinkClick(object sender, RoutedEventArgs e)
        {
            Hyperlink hyperlink = (Hyperlink)sender;
            WebLinkHelper.OpenUrl(hyperlink.NavigateUri.ToString());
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
