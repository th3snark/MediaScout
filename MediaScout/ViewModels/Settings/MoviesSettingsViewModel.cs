using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Movies panel: the folders to scan, how movie files and folders are named, and which artwork and extras are fetched.</summary>
    public sealed partial class MoviesSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsInteraction _interaction;

        public MoviesSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _interaction = interaction;
            LoadFolders();
        }

        public ObservableCollection<string> MovieFolders { get; } = [];

        public string MovieFileNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        public string MovieFolderNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>What the file name format gives for a sample movie, or "invalid" while it cannot be used.</summary>
        public string MovieFileNameExample => Example(MovieFileNameFormat, ".ext", folder: false);

        /// <summary>What the folder name format gives for a sample movie, or "invalid" while it cannot be used.</summary>
        public string MovieFolderNameExample => Example(MovieFolderNameFormat, string.Empty, folder: true);

        public bool GetMoviePosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool GetMovieFilePosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool MoveMovieFiles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool RenameMovieFiles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SaveMovieActors
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SaveMovieCrew
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool FetchTechnicalInfo
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>Ticking or clearing "all images" ticks or clears the poster and backdrop options with it.</summary>
        public bool DownloadAllMovieImages
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    DownloadAllMovieBackdrops = value;
                    DownloadAllMoviePosters = value;
                }
            }
        }

        public bool DownloadAllMoviePosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllMovieBackdrops
        {
            get => Get<bool>();
            set => Set(value);
        }

        [RelayCommand]
        private void SetMovieFolders()
        {
            System.Collections.Generic.IReadOnlyList<string>? folders = _interaction.EditFolders(movies: true);
            if (folders == null)
            {
                return;
            }

            Store.SetList("MovieFolders", folders);
            Store.Save();
            LoadFolders();
            Messenger.Send(new MovieFoldersChangedMessage());
        }

        private void LoadFolders()
        {
            MovieFolders.Clear();
            foreach (string folder in Store.GetList("MovieFolders"))
            {
                MovieFolders.Add(folder);
            }
        }

        protected override void Reloaded() => LoadFolders();

        protected override void TextEdited(string name, string text)
        {
            if (name == nameof(MovieFileNameFormat))
            {
                OnPropertyChanged(nameof(MovieFileNameExample));
            }
            else if (name == nameof(MovieFolderNameFormat))
            {
                OnPropertyChanged(nameof(MovieFolderNameExample));
            }
        }

        // Sample args match MovieScout.GetNamingFormatArgs' positional order exactly ({0}=Title, {1}=Year, {2}=Resolution, {3}=VideoCodec,
        // {4}=AspectRatio, {5}=AudioCodec, {6}=AudioChannels, {7}/{8}=the TMDB ID tags), so the preview shows what a real rename produces. The technical samples are
        // sanitised the way MovieScout.SanitizedTechInfoToken does it (a fixed replacement character, not the user's): AspectRatio's
        // sample "2.40:1" always contains a colon, so without that the preview would show a value the real rename never produces. The
        // folder preview applies the same clean-up MovieScout.GetMovieFolderName does, so it does not show a stale "Movie Name ()".
        private string Example(string format, string extension, bool folder)
        {
            try
            {
                object?[] args =
                [
                    "Movie Name",
                    "2009",
                    "1080p",
                    "H.264",
                    StreamDetailsDisplayHelper.SanitizeForNaming("2.40:1"),
                    "AAC",
                    "5.1",
                    "{tmdb-19995}",
                    "[tmdbid-19995]",
                ];
                string? replaceChar = Store.Get<string?>("FileNameReplaceChar");
                string name = (folder ? NamingFormatter.FormatFolderName(format, args, replaceChar) : NamingFormatter.FormatFileName(format, args, replaceChar)) + extension;
                return string.IsNullOrEmpty(name) ? "invalid" : name;
            }
            catch (FormatException)
            {
                return "invalid"; // a half-typed format such as "{" or "{9}" has no valid preview
            }
        }
    }
}
