using System.Collections.Generic;
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Factories;
using MediaScout.GUITypes;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.Models;
using MediaScout.Models.XML;
using Microsoft.Win32;

namespace MediaScout.Services
{
    public class DialogService : IDialogService
    {
        private readonly ChangeImageDialogFactory _changeImageDialogFactory;
        private readonly ChangeTVBannerDialogFactory _changeTVBannerDialogFactory;
        private readonly ChangePersonImageDialogFactory _changePersonImageDialogFactory;
        private readonly IMessenger _messenger;

        public DialogService(ChangeImageDialogFactory changeImageDialogFactory, ChangeTVBannerDialogFactory changeTVBannerDialogFactory,
            ChangePersonImageDialogFactory changePersonImageDialogFactory, IMessenger messenger)
        {
            _changeImageDialogFactory = changeImageDialogFactory;
            _changeTVBannerDialogFactory = changeTVBannerDialogFactory;
            _changePersonImageDialogFactory = changePersonImageDialogFactory;
            _messenger = messenger;
        }

        public bool TryShowSaveFileDialog(string suggestedFileName, string filter, string defaultExt, out string? filePath)
        {
            SaveFileDialog saveFileDialog = new()
            {
                FileName = suggestedFileName,
                Filter = filter,
                DefaultExt = defaultExt
            };

            if (saveFileDialog.ShowDialog(Application.Current.MainWindow) == true)
            {
                filePath = saveFileDialog.FileName;
                return true;
            }

            filePath = null;
            return false;
        }

        public void ShowError(string message)
        {
            // Callers include operation threads, and the owner window can only be read on the UI thread.
            Application.Current.Dispatcher.Invoke(() =>
                Helpers.AppMessageBox.Show(Application.Current.MainWindow, message, Helpers.MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Error));
        }

        public bool ShowConfirmation(string message)
        {
            return Helpers.AppMessageBox.Show(Application.Current.MainWindow, message, Helpers.MessageCaptions.Confirm, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        public bool ConfirmStrip(string message)
        {
            return Helpers.AppMessageBox.Show(Application.Current.MainWindow, message, Helpers.MessageCaptions.Strip, MessageBoxButton.YesNo, MessageBoxImage.Exclamation, MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        public (DecisionType Decision, string? Term, string? Year, string? IdOrSlug) ShowSearchTermPrompt(
            string searchObjectName, string? term, string? year, bool forced, bool canUserSkip, bool isMovieSearch, string? idOrSlug)
        {
            PromptForSearchTermDialog dialog = new(searchObjectName, term, year, forced, canUserSkip, isMovieSearch, idOrSlug)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
            return (dialog.Decision, dialog.Term, dialog.Year, dialog.IdOrSlug);
        }

        public (DecisionType Decision, object? Selected) ShowSearchResultSelection(
            string searchObjectName, object[]? results, bool isMovieSelection, bool canUserSkip)
        {
            SelectResultDialog dialog = new(searchObjectName, results, isMovieSelection, canUserSkip)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
            return (dialog.Decision, dialog.Selected);
        }

        public string? ShowTitleSelection(MovieXML movieXml)
        {
            TitleSelectionDialog dialog = new(movieXml)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
            return dialog.SelectedTitle;
        }

        public string? ShowTitleSelection(TVShowXML tvShowXml)
        {
            TitleSelectionDialog dialog = new(tvShowXml)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
            return dialog.SelectedTitle;
        }

        public (ImageWindowDecisionbType Decision, PosterXML? SelectedPosterXML, Poster? SelectedPoster) ShowChangeImageDialog(
            string directory, string id, bool isMovie, int seasonNumber, bool isPosterDialog)
        {
            ChangeImageDialog dialog = _changeImageDialogFactory.Create(directory, id, isMovie, seasonNumber, isPosterDialog);
            dialog.Owner = Application.Current.MainWindow;
            dialog.ShowDialog();
            return (dialog.Decision, dialog.SelectedPosterXML, dialog.SelectedPoster);
        }

        public (bool DownloadAll, PosterXML? SelectedPoster) ShowChangeTVBannerDialog(string tvShowID, int seasonNumber)
        {
            ChangeTVBannerDialog dialog = _changeTVBannerDialogFactory.Create(tvShowID, seasonNumber);
            dialog.Owner = Application.Current.MainWindow;
            dialog.ShowDialog();
            return (dialog.DownloadAll, dialog.SelectedPoster);
        }

        public (ImageWindowDecisionbType Decision, PersonXML? SelectedActor, PosterXML? SelectedPosterXML, Poster? SelectedPoster) ShowChangePersonImageDialog(
            string id, string? actorsName, string? actorsID, bool isMovieActor)
        {
            ChangePersonImageDialog dialog = _changePersonImageDialogFactory.Create(id, actorsName, actorsID, isMovieActor);
            dialog.Owner = Application.Current.MainWindow;
            dialog.ShowDialog();
            return (dialog.Decision, dialog.SelectedActor, dialog.SelectedPosterXML, dialog.SelectedPoster);
        }

        public Subtitle? ShowSubtitleSelection(string itemName, IEnumerable<Subtitle> results)
        {
            SubtitleSelectionDialog dialog = new(itemName, results)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
            return dialog.Selected;
        }

        public void ShowSubtitleManagement(TranscriptContext context, string videoFilePath, string sidecarDirectory, string[] allowedSubtitleExtensions, bool isUsingCustomFolder)
        {
            SubtitleManagementDialog dialog = new(context, videoFilePath, sidecarDirectory, allowedSubtitleExtensions, isUsingCustomFolder, _messenger)
            {
                Owner = Application.Current.MainWindow
            };
            dialog.ShowDialog();
        }
    }
}
