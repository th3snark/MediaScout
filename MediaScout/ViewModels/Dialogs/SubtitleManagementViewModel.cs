using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Models;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// Lists a single video's external subtitle sidecars and lets the user permanently delete one or all of them. There is
    /// deliberately no separate "Redownload" action - an earlier version had one, but it was just Delete under a different
    /// confirmation message (no standalone "fetch just this one file now" capability exists yet to make it actually redownload
    /// anything). Re-running Process is what actually redownloads a deleted subtitle, and only if automatic download is enabled
    /// for its language, which Delete's own tooltip says explicitly. Also deliberately no MediaScout-vs-user-provided distinction -
    /// it was only ever a naming guess (a user naming their own file the standard way would be misclassified), and it never
    /// actually excluded anything from deletion, only changed the confirmation wording.
    /// </summary>
    public sealed partial class SubtitleManagementViewModel : DialogViewModel
    {
        private readonly TranscriptContext _context;
        private readonly IMessenger _messenger;
        private readonly string _videoFilePath;
        private readonly string _videoBaseName;
        private readonly string _sidecarDirectory;
        private readonly string[] _allowedSubtitleExtensions;
        private readonly bool _isUsingCustomFolder;
        private readonly Func<string, bool> _confirm;
        private readonly Action<string> _showError;
        private readonly Action<string> _deleteFile;

        /// <param name="confirm">Asks the user to confirm a deletion (given the question).</param>
        /// <param name="showError">Reports a file that could not be deleted.</param>
        /// <param name="deleteFile">Deletes one file; by default to the Recycle Bin.</param>
        public SubtitleManagementViewModel(
            TranscriptContext context, string videoFilePath, string sidecarDirectory, string[] allowedSubtitleExtensions, bool isUsingCustomFolder,
            IMessenger messenger, Func<string, bool> confirm, Action<string> showError, Action<string>? deleteFile = null)
        {
            _context = context;
            _messenger = messenger;
            _videoFilePath = videoFilePath;
            _videoBaseName = Path.GetFileNameWithoutExtension(videoFilePath);
            _sidecarDirectory = sidecarDirectory;
            _allowedSubtitleExtensions = allowedSubtitleExtensions;
            _isUsingCustomFolder = isUsingCustomFolder;
            _confirm = confirm;
            _showError = showError;
            _deleteFile = deleteFile ?? (path => FileSystemHelper.DeleteFile(path, sendToRecycleBin: true));

            // An episode's dialog names the episode too ("Multi Show S01E01"), not just the show.
            ItemName = context.Season is int season && context.Episode is int episode
                ? $"{context.ItemName} S{season:00}E{episode:00}"
                : context.ItemName;
            RefreshRows();
        }

        public string? ItemName { get; }

        public ObservableCollection<SubtitleSidecarRow> Rows { get; } = [];

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
        public partial SubtitleSidecarRow? SelectedRow { get; set; }

        public bool IsEmpty => Rows.Count == 0;

        private void Log(string text, MediaScoutMessage.MessageType type) => _messenger.Send(new TranscriptLineMessage(text, type, _context));

        private void RefreshRows()
        {
            Rows.Clear();
            foreach (FileInfo sidecar in SubtitleSidecarHelper.EnumerateExistingSidecars(_sidecarDirectory, _videoBaseName, _allowedSubtitleExtensions)
                        .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
            {
                Rows.Add(new SubtitleSidecarRow(sidecar));
            }

            SelectedRow = null;
            OnPropertyChanged(nameof(IsEmpty));
            DeleteAllCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand(CanExecute = nameof(CanDelete))]
        private void Delete()
        {
            if (SelectedRow is not SubtitleSidecarRow row)
            {
                return;
            }

            if (!_confirm($"Delete \"{row.FileName}\"?"))
            {
                return;
            }

            Log($"Deleting Subtitle {row.FileName}", MediaScoutMessage.MessageType.Task);
            Log(DeleteFile(row) ? "Done" : "Failed", MediaScoutMessage.MessageType.TaskResult);
            RefreshRows();
        }

        private bool CanDelete() => SelectedRow != null;

        [RelayCommand(CanExecute = nameof(CanDeleteAll))]
        private void DeleteAll()
        {
            if (Rows.Count == 0)
            {
                return;
            }

            if (!_confirm($"Delete all {Rows.Count} subtitle file(s) listed above?"))
            {
                return;
            }

            Log($"Deleting {Rows.Count} Subtitle(s)", MediaScoutMessage.MessageType.Task);
            int total = Rows.Count;
            int deletedCount = Rows.ToList().Count(DeleteFile);
            Log(deletedCount == total ? "Done" : $"Deleted {deletedCount} of {total}", MediaScoutMessage.MessageType.TaskResult);
            RefreshRows();
        }

        private bool CanDeleteAll() => Rows.Count > 0;

        // Returns false (without throwing) on failure, so callers can log a TaskResult either way rather than leaving the paired
        // Task line dangling.
        private bool DeleteFile(SubtitleSidecarRow row)
        {
            try
            {
                _deleteFile(row.FullPath);
                if (_isUsingCustomFolder)
                {
                    CustomSubtitleFolderIndex.Release(_sidecarDirectory, row.FileName, _videoFilePath);
                }

                _messenger.Send(new SubtitleFileChangedMessage(row.FullPath));
                return true;
            }
            catch (Exception ex)
            {
                _showError($"Unable to delete \"{row.FileName}\": {ex.Message}");
                return false;
            }
        }

        [RelayCommand]
        private void Close() => Close(null);
    }

    /// <summary>One subtitle file beside the video, as the grid shows it.</summary>
    public sealed class SubtitleSidecarRow
    {
        public string FileName { get; }

        public string FullPath { get; }

        public string SizeDisplay { get; }

        public string ModifiedDisplay { get; }

        public SubtitleSidecarRow(FileInfo file)
        {
            FileName = file.Name;
            FullPath = file.FullName;
            SizeDisplay = $"{file.Length / 1024.0:0.#} KB";
            ModifiedDisplay = file.LastWriteTime.ToString("g");
        }
    }
}
