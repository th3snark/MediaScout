using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.XML;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>
    /// What the image-choosing dialogs have in common: a gallery of images found online and one of the user's local image files, a
    /// single choice across the two, and the decision that goes back to the caller. Local files can be added and deleted here; what
    /// is found online, and what "Download All" does, is up to each dialog.
    /// </summary>
    public abstract partial class ImageChoiceViewModel : DialogViewModel
    {
        private readonly Func<string, bool> _confirm;
        private readonly Action<string> _showError;
        private readonly Func<IReadOnlyList<string>?> _pickImageFiles;
        private bool _canChoose;

        /// <param name="confirm">Asks a Yes/No question (given the question); true when answered Yes.</param>
        /// <param name="showError">Reports a local file that could not be added.</param>
        /// <param name="pickImageFiles">Lets the user pick local image files to add; null or empty when cancelled.</param>
        protected ImageChoiceViewModel(Func<string, bool> confirm, Action<string> showError, Func<IReadOnlyList<string>?> pickImageFiles)
        {
            _confirm = confirm;
            _showError = showError;
            _pickImageFiles = pickImageFiles;
            RemoteStatus = "Loading...";
            LocalStatus = InitialLocalStatus;
        }

        /// <summary>
        /// Removes one local image file. By default it goes to the Recycle Bin, so a mistaken delete can be undone; a test supplies its
        /// own so it does not fill the user's bin.
        /// </summary>
        public Action<string> DeleteLocalFile { get; init; } = path => FileSystemHelper.DeleteFile(path, sendToRecycleBin: true);

        /// <summary>The images found online.</summary>
        public ObservableCollection<PosterXML> RemoteImages { get; } = [];

        /// <summary>The user's own image files.</summary>
        public ObservableCollection<Poster> LocalImages { get; } = [];

        /// <summary>The image chosen from the online ones. Choosing one clears the local choice, and the other way round: there is only ever one.</summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
        public partial PosterXML? SelectedRemote { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteSelectedLocalCommand))]
        public partial Poster? SelectedLocal { get; set; }

        partial void OnSelectedRemoteChanged(PosterXML? value)
        {
            if (value != null)
            {
                SelectedLocal = null;
            }
        }

        partial void OnSelectedLocalChanged(Poster? value)
        {
            if (value != null)
            {
                SelectedRemote = null;
            }
        }

        /// <summary>The message over the online gallery while it loads, and when it has nothing to show.</summary>
        [ObservableProperty]
        public partial string RemoteStatus { get; set; }

        [ObservableProperty]
        public partial bool IsRemoteStatusVisible { get; set; } = true;

        /// <summary>The message over the local gallery when it is empty.</summary>
        [ObservableProperty]
        public partial string LocalStatus { get; set; }

        [ObservableProperty]
        public partial bool IsLocalStatusVisible { get; set; } = true;

        /// <summary>True once there is something to choose from; stays true after that.</summary>
        public bool CanChoose
        {
            get => _canChoose;
            private set => SetProperty(ref _canChoose, value);
        }

        /// <summary>True once online images have loaded and "Download All" is allowed for this dialog.</summary>
        [ObservableProperty]
        public partial bool CanDownloadAll { get; set; }

        /// <summary>What the caller is told: the kind of choice made, or Cancel.</summary>
        public ImageWindowDecisionbType Decision { get; private set; } = ImageWindowDecisionbType.Cancel;

        public PosterXML? ChosenRemote { get; private set; }

        public Poster? ChosenLocal { get; private set; }

        /// <summary>What the local gallery's message says before it has been filled (the first look at the folder).</summary>
        protected virtual string InitialLocalStatus => "Loading...";

        protected abstract string NoRemoteMessage { get; }

        protected abstract string NoLocalMessage { get; }

        /// <summary>Whether "Download All" can be used for the online images that loaded.</summary>
        protected virtual bool DownloadAllAllowed => true;

        /// <summary>Shows what was found online (and enables choosing and downloading), or says that there was nothing.</summary>
        protected void ShowRemote(IReadOnlyCollection<PosterXML>? found)
        {
            if (found == null || found.Count == 0)
            {
                RemoteStatus = NoRemoteMessage;
                return;
            }

            CanDownloadAll = DownloadAllAllowed;
            CanChoose = true;
            IsRemoteStatusVisible = false;
            foreach (PosterXML image in found)
            {
                RemoteImages.Add(image);
            }

            SelectedRemote = RemoteImages[0]; // the first one is offered, as the gallery always has
        }

        /// <summary>Adds the local image files named, reporting any that cannot be read, and shows the gallery's message if it is still empty.</summary>
        protected void AddLocalFiles(IEnumerable<string> fileNames)
        {
            foreach (string fileName in fileNames)
            {
                try
                {
                    LocalImages.Add(new Poster(fileName));
                    RefreshLocalStatus();
                }
                catch (Exception ex)
                {
                    _showError(ex.Message);
                }
            }
        }

        protected void RefreshLocalStatus()
        {
            if (LocalImages.Count == 0)
            {
                IsLocalStatusVisible = true;
                LocalStatus = NoLocalMessage;
            }
            else
            {
                CanChoose = true;
                IsLocalStatusVisible = false;
            }
        }

        /// <summary>Picks a local file for the first time: with no online image chosen yet, the first local one is offered.</summary>
        protected void OfferFirstLocalImage()
        {
            if (SelectedRemote == null && SelectedLocal == null && LocalImages.Count > 0)
            {
                SelectedLocal = LocalImages[0];
            }
        }

        /// <summary>Loads the galleries; the token is cancelled when the dialog is closed, which ends the online lookup quietly.</summary>
        public abstract Task LoadAsync(CancellationToken cancellationToken);

        [RelayCommand(CanExecute = nameof(CanChooseSelection))]
        private void Choose()
        {
            if (SelectedRemote != null)
            {
                Decision = ImageWindowDecisionbType.PosterSelected;
                ChosenRemote = SelectedRemote;
            }
            else
            {
                Decision = ImageWindowDecisionbType.LocalPosterSelected;
                ChosenLocal = SelectedLocal;
            }

            Close(true);
        }

        private bool CanChooseSelection() => SelectedRemote != null || SelectedLocal != null;

        [RelayCommand]
        private void Cancel()
        {
            Decision = ImageWindowDecisionbType.Cancel;
            Close(false);
        }

        [RelayCommand]
        private void DownloadAll()
        {
            Decision = ImageWindowDecisionbType.DownloadAll;
            Close(true);
        }

        [RelayCommand]
        private void AddLocal()
        {
            IReadOnlyList<string>? files = _pickImageFiles();
            if (files != null)
            {
                AddLocalFiles(files);
            }
        }

        [RelayCommand]
        private void DeleteAllLocal()
        {
            if (LocalImages.Count == 0)
            {
                return;
            }

            if (!_confirm("Are you sure you want to delete all local images? They are sent to the Recycle Bin, except on a network drive, which has none."))
            {
                return;
            }

            foreach (Poster poster in LocalImages)
            {
                DeleteFile(poster);
            }

            LocalImages.Clear();
            RefreshLocalStatus();
        }

        [RelayCommand(CanExecute = nameof(CanDeleteSelectedLocal))]
        private void DeleteSelectedLocal()
        {
            if (SelectedLocal is not Poster poster)
            {
                return;
            }

            if (!_confirm("Are you sure you want to delete this local image? It is sent to the Recycle Bin, except on a network drive, which has none."))
            {
                return;
            }

            DeleteFile(poster);
            LocalImages.Remove(poster);
            if (LocalImages.Count == 0)
            {
                RefreshLocalStatus();
            }
        }

        private bool CanDeleteSelectedLocal() => SelectedLocal != null;

        private void DeleteFile(Poster poster)
        {
            string filePath = poster.PosterUri!;
            if (File.Exists(filePath))
            {
                DeleteLocalFile(filePath);
            }
        }

        /// <summary>The local files in a folder whose names are a prefix followed by optional digits and ".jpg" (e.g. "folder.jpg", "folder2.jpg").</summary>
        protected static IEnumerable<string> LocalFilesStartingWith(string folderPath, string filePrefix)
        {
            string pattern = string.Format(@"{0}\d*\.jpg", System.Text.RegularExpressions.Regex.Escape(filePrefix));
            return new DirectoryInfo(folderPath).GetFiles()
                .Where(file => System.Text.RegularExpressions.Regex.IsMatch(file.Name, pattern))
                .Select(file => file.FullName);
        }
    }
}
