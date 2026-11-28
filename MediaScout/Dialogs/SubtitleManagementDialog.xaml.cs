using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Models;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    // Lists a single video's external subtitle sidecars and lets the user permanently delete one or all of them - the rules
    // (and why there is no "Redownload") are on SubtitleManagementViewModel.
    public partial class SubtitleManagementDialog : Window
    {
        public SubtitleManagementDialog(TranscriptContext context, string videoFilePath, string sidecarDirectory, string[] allowedSubtitleExtensions, bool isUsingCustomFolder, IMessenger messenger)
        {
            InitializeComponent();

            SubtitleManagementViewModel viewModel = new(
                context, videoFilePath, sidecarDirectory, allowedSubtitleExtensions, isUsingCustomFolder, messenger,
                question => Helpers.AppMessageBox.Show(this, question, Helpers.MessageCaptions.Subtitles, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes,
                message => Helpers.AppMessageBox.Show(this, message, Helpers.MessageCaptions.Subtitles, MessageBoxButton.OK, MessageBoxImage.Error));
            viewModel.CloseRequested += _ => Close();
            DataContext = viewModel;
        }
    }
}
