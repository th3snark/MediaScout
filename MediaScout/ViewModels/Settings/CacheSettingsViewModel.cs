using System;
using System.IO;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Cache panel: the metadata cache and the People images folder, how much each holds, and clearing them.</summary>
    public sealed partial class CacheSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsHost _host;
        private readonly ISettingsInteraction _interaction;

        public CacheSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsHost host, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _host = host;
            _interaction = interaction;
            RefreshStatistics();
        }

        /// <summary>Where the metadata cache lives (set by the application, not by the user).</summary>
        public string CacheLocation => _host.CacheDirectory;

        public string MovieCacheStats { get; private set; } = string.Empty;

        public string TVCacheStats { get; private set; } = string.Empty;

        public string TotalCacheStats { get; private set; } = string.Empty;

        public string ImagesByNameStats { get; private set; } = string.Empty;

        public string ImagesByNameLocation
        {
            get => GetText();
            set => SetText(value);
        }

        public bool ImagesByNameEnabled
        {
            get => Get<bool>();
            set => Set(value);
        }

        [RelayCommand]
        private void EmptyCache()
        {
            _host.EmptyCache();
            RefreshStatistics();
        }

        [RelayCommand]
        private void OpenCache() => _host.OpenCacheFolder();

        [RelayCommand]
        private void BrowseImagesByName()
        {
            string start = Directory.Exists(ImagesByNameLocation) ? ImagesByNameLocation : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string? picked = _interaction.BrowseForFolder("Select Images By Name folder", start);
            if (picked != null)
            {
                ImagesByNameLocation = picked;
                CommitPending();
            }
        }

        [RelayCommand]
        private void OpenImagesByName() => _interaction.OpenFolder(ImagesByNameLocation);

        [RelayCommand]
        private void ClearImagesByName()
        {
            if (!Directory.Exists(ImagesByNameLocation))
            {
                return;
            }

            if (!_interaction.Confirm("Are you sure you want to clear the ImagesByName folder?", MessageCaptions.ClearCache, System.Windows.MessageBoxImage.Exclamation))
            {
                return;
            }

            DirectoryInfo folder = new(ImagesByNameLocation);
            foreach (FileInfo file in folder.GetFiles())
            {
                file.Delete();
            }

            foreach (DirectoryInfo subFolder in folder.GetDirectories())
            {
                subFolder.Delete(true);
            }

            RefreshStatistics();
        }

        // The People images statistics follow the saved folder, so they refresh once a changed location is saved - not as it is typed.
        protected override void TextCommitted(string name, string stored) => RefreshStatistics();

        protected override void Reloaded() => RefreshStatistics();

        private void RefreshStatistics()
        {
            (int fileCount, long byteCount) = FolderStatistics(ImagesByNameLocation);
            ImagesByNameStats = $"{fileCount} files, {FormatByteCount(byteCount)}";

            (int movieFiles, long movieBytes) = FolderStatistics(Path.Combine(CacheLocation, "MovieCache"));
            (int tvFiles, long tvBytes) = FolderStatistics(Path.Combine(CacheLocation, "TVCache"));
            MovieCacheStats = $"Movie Cache: {movieFiles} files, {FormatByteCount(movieBytes)}";
            TVCacheStats = $"TV Show Cache: {tvFiles} files, {FormatByteCount(tvBytes)}";
            TotalCacheStats = $"Total: {movieFiles + tvFiles} files, {FormatByteCount(movieBytes + tvBytes)}";

            OnPropertyChanged(nameof(CacheLocation));
            OnPropertyChanged(nameof(ImagesByNameStats));
            OnPropertyChanged(nameof(MovieCacheStats));
            OnPropertyChanged(nameof(TVCacheStats));
            OnPropertyChanged(nameof(TotalCacheStats));
        }

        private static (int FileCount, long ByteCount) FolderStatistics(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return (0, 0L);
            }

            string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            long byteCount = 0L;
            foreach (string file in files)
            {
                byteCount += new FileInfo(file).Length;
            }

            return (files.Length, byteCount);
        }

        /// <summary>A size as B, KB, MB or GB with up to two decimals, e.g. "1.5 KB".</summary>
        public static string FormatByteCount(long byteCount)
        {
            string[] units = ["B", "KB", "MB", "GB"];
            double size = byteCount;
            int unitIndex = 0;
            while (size >= 1024 && unitIndex < units.Length - 1)
            {
                size /= 1024;
                unitIndex++;
            }

            return string.Format("{0:0.##} {1}", size, units[unitIndex]);
        }
    }
}
