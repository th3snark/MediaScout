using System.IO;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Folder Monitoring panel: the drop-box folders watched for new movies and episodes, and whether each is being watched.</summary>
    public sealed partial class FolderMonitoringSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsInteraction _interaction;
        private bool _tvFolderExists;
        private bool _movieFolderExists;
        private bool _tvWatcher;
        private bool _movieWatcher;

        public FolderMonitoringSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _interaction = interaction;
            ReadWatchers();
        }

        public string TVDropBoxLocation
        {
            get => GetText();
            set => SetText(value);
        }

        public string MovieDropBoxLocation
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>Monitoring can only be switched on once the drop-box folder exists.</summary>
        public bool CanMonitorTVFolder => _tvFolderExists;

        public bool CanMonitorMovieFolder => _movieFolderExists;

        /// <summary>Whether the TV drop box is being watched. The main window keeps this setting, so changing it announces the change rather than saving it here.</summary>
        public bool TVFSWatcher
        {
            get => _tvWatcher;
            set
            {
                if (_tvWatcher != value)
                {
                    _tvWatcher = value;
                    OnPropertyChanged();
                    Messenger.Send(new TVFSWatcherEnabledChangedMessage(value));
                }
            }
        }

        public bool MovieFSWatcher
        {
            get => _movieWatcher;
            set
            {
                if (_movieWatcher != value)
                {
                    _movieWatcher = value;
                    OnPropertyChanged();
                    Messenger.Send(new MovieFSWatcherEnabledChangedMessage(value));
                }
            }
        }

        [RelayCommand]
        private void BrowseTVDropBox()
        {
            string? picked = _interaction.BrowseForFolder("Select TV Shows DropBox folder", TVDropBoxLocation);
            if (picked != null)
            {
                TVDropBoxLocation = picked;
                CommitPending();
            }
        }

        [RelayCommand]
        private void BrowseMovieDropBox()
        {
            string? picked = _interaction.BrowseForFolder("Select Movies DropBox folder", MovieDropBoxLocation);
            if (picked != null)
            {
                MovieDropBoxLocation = picked;
                CommitPending();
            }
        }

        protected override void TextCommitted(string name, string stored)
        {
            if (name == nameof(TVDropBoxLocation))
            {
                SetTVFolderExists(stored);
                Messenger.Send(new TVDropBoxPathChangedMessage(stored));
            }
            else if (name == nameof(MovieDropBoxLocation))
            {
                SetMovieFolderExists(stored);
                Messenger.Send(new MovieDropBoxPathChangedMessage(stored));
            }
        }

        protected override void Reloaded() => ReadWatchers();

        // The watch tick only shows as ticked once its folder is there to watch.
        private void ReadWatchers()
        {
            SetTVFolderExists(TVDropBoxLocation);
            SetMovieFolderExists(MovieDropBoxLocation);
            _tvWatcher = _tvFolderExists && Store.Get<bool>(nameof(TVFSWatcher));
            _movieWatcher = _movieFolderExists && Store.Get<bool>(nameof(MovieFSWatcher));
        }

        private void SetTVFolderExists(string path)
        {
            _tvFolderExists = Directory.Exists(path);
            OnPropertyChanged(nameof(CanMonitorTVFolder));
        }

        private void SetMovieFolderExists(string path)
        {
            _movieFolderExists = Directory.Exists(path);
            OnPropertyChanged(nameof(CanMonitorMovieFolder));
        }
    }
}
