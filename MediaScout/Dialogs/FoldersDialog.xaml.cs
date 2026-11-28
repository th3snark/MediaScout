using System.Collections.Generic;
using System.Linq;
using System.Windows;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class FoldersDialog : Window
    {
        private readonly FoldersViewModel _viewModel;

        public FoldersDialog(bool isMovieFoldersDialog)
        {
            InitializeComponent();

            System.Collections.Specialized.StringCollection directoryCollection = isMovieFoldersDialog
                ? Properties.Settings.Default.MovieFolders
                : Properties.Settings.Default.TVFolders;

            _viewModel = new FoldersViewModel(
                isMovieFoldersDialog,
                directoryCollection?.Cast<string>(),
                PickFolder,
                folder => Helpers.AppMessageBox.Show(this, $"Are you sure you want to remove '{folder}' from the list?", Helpers.MessageCaptions.Folders,
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;

            // One dialog, two functions: each gets its own fixed name (see DialogNames).
            Title = isMovieFoldersDialog ? Helpers.DialogNames.MovieFoldersTitle : Helpers.DialogNames.TVFoldersTitle;
            System.Windows.Automation.AutomationProperties.SetAutomationId(this, isMovieFoldersDialog ? Helpers.DialogNames.MovieFoldersId : Helpers.DialogNames.TVFoldersId);
        }

        /// <summary>
        /// The folder list as edited by the user - read this after <see cref="Window.ShowDialog"/>
        /// returns true rather than reaching into the list control directly.
        /// </summary>
        public IReadOnlyList<string> Folders => [.. _viewModel.Folders];

        private static string? PickFolder(string description)
        {
            System.Windows.Forms.FolderBrowserDialog folderBrowserDialog = new() { Description = description };
            return folderBrowserDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? folderBrowserDialog.SelectedPath : null;
        }
    }
}
