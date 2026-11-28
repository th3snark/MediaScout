using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.Messages;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The TV Shows panel: the folders to scan, how episode files, show folders and season folders are named, and which artwork and extras are fetched.</summary>
    public sealed partial class TVShowsSettingsViewModel : SettingsPanelViewModel
    {
        private readonly ISettingsInteraction _interaction;

        public TVShowsSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _interaction = interaction;
            LoadFolders();
        }

        public ObservableCollection<string> TVFolders { get; } = [];

        #region Naming

        public string TVFileNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        public string TVFolderNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        public string SeasonFolderName
        {
            get => GetText();
            set => SetText(value);
        }

        public string SpecialsFolderName
        {
            get => GetText();
            set => SetText(value);
        }

        public string SeasonNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        public string SpecialNameFormat
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>How many digits the season number in an episode file name is padded to; a whole number, 0 or more.</summary>
        public string SeasonNumZeroPadding
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>How many digits the season number in a season folder name is padded to; a whole number, 0 or more.</summary>
        public string SeasonFolderNumZeroPadding
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>How many digits the episode number in an episode file name is padded to; a whole number, 0 or more.</summary>
        public string EpisodeNumZeroPadding
        {
            get => GetText();
            set => SetText(value);
        }

        public string TVRenameExample => EpisodeExample();

        public string TVFolderRenameExample => Safely(() => NamingFormatter.FormatFolderName(TVFolderNameFormat, SeriesArgs, ReplaceChar));

        public string SeasonNameFormatExample => Safely(() => SeasonExample(SeasonNameFormat, "1", "Season Name"));

        public string SpecialNameFormatExample => Safely(() => SeasonExample(SpecialNameFormat, "0", string.Empty));

        // A padding that is not a whole number of 0 or more reverts to the saved one rather than being saved.
        protected override bool IsValidText(string name, string typed) =>
            name is not (nameof(SeasonNumZeroPadding) or nameof(SeasonFolderNumZeroPadding) or nameof(EpisodeNumZeroPadding))
            || (int.TryParse(typed, NumberStyles.Integer, CultureInfo.CurrentCulture, out int padding) && padding >= 0);

        protected override void TextEdited(string name, string text)
        {
            switch (name)
            {
                case nameof(TVFileNameFormat):
                case nameof(SeasonNumZeroPadding):
                case nameof(EpisodeNumZeroPadding):
                    OnPropertyChanged(nameof(TVRenameExample));
                    break;
                case nameof(TVFolderNameFormat):
                    OnPropertyChanged(nameof(TVFolderRenameExample));
                    break;
                case nameof(SeasonNameFormat):
                    OnPropertyChanged(nameof(SeasonNameFormatExample));
                    break;
                case nameof(SpecialNameFormat):
                    OnPropertyChanged(nameof(SpecialNameFormatExample));
                    break;
                case nameof(SeasonFolderNumZeroPadding):
                    OnPropertyChanged(nameof(SeasonNameFormatExample));
                    OnPropertyChanged(nameof(SpecialNameFormatExample));
                    break;
            }
        }

        private string? ReplaceChar => Store.Get<string?>("FileNameReplaceChar");

        // Sample args match TVScout.GetSeriesNamingFormatArgs' positional order exactly ({0}=SeriesName, {1}=FirstAiredYear, {2}/{3}=the
        // TheTVDB ID tags) - a smaller,
        // independently indexed set than the file format's, since a show's own folder is named before any episode-level data exists.
        private static readonly object?[] SeriesArgs = ["Series Name", "2010", "{tvdb-81189}", "[tvdbid-81189]"];

        // Sample args match TVScout.GetEpisodeNamingFormatArgs' positional order exactly ({0}=SeriesName, {1}=SeasonNumber,
        // {2}=EpisodeName, {3}=EpisodeNumber, {4}=Resolution, {5}=VideoCodec, {6}=AspectRatio, {7}=AudioCodec, {8}=AudioChannels,
        // {9}=FirstAiredYear) so the preview shows what a real rename produces. The technical samples are sanitised the way
        // StreamDetailsDisplayHelper.SanitizeForNaming does (a fixed replacement character, not the user's): AspectRatio's sample "2.40:1"
        // always contains a colon, so without that the preview would show a value the real rename never produces.
        private string EpisodeExample() => Safely(() => NamingFormatter.FormatFileName(
            TVFileNameFormat,
            [
                "Series Name",
                "1".PadLeft(int.Parse(SeasonNumZeroPadding, CultureInfo.CurrentCulture), '0'),
                "Episode Name",
                "3".PadLeft(int.Parse(EpisodeNumZeroPadding, CultureInfo.CurrentCulture), '0'),
                "1080p",
                "H.264",
                StreamDetailsDisplayHelper.SanitizeForNaming("2.40:1"),
                "AAC",
                "5.1",
                "2010",
            ],
            ReplaceChar) + ".ext");

        // Sample args match TVScout.GetSeasonNamingFormatArgs' positional order exactly ({0}=SeriesName, {1}=SeasonNumber, {2}=StartYear,
        // {3}=EndYear, {4}=SeasonName); shared by the Season and Special previews since they take the same variables. The same clean-up
        // TVScout.BuildSeasonFolderName applies, so an empty year does not show a stale "()".
        private string SeasonExample(string format, string seasonNumber, string seasonName) => NamingFormatter.FormatFolderName(
            format,
            ["Series Name", seasonNumber.PadLeft(int.Parse(SeasonFolderNumZeroPadding, CultureInfo.CurrentCulture), '0'), "2010", "2011", seasonName],
            ReplaceChar,
            isSeasonFolder: true);

        // A format or padding that is half typed (or a zero-pad box that is empty for a moment) has no preview.
        private static string Safely(Func<string> example)
        {
            try
            {
                string result = example();
                return string.IsNullOrEmpty(result) ? "invalid" : result;
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                return "invalid";
            }
        }

        #endregion

        #region Processing options

        public bool GetSeriesPosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool GetSeasonPosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool GetEpisodePosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool MoveTVFiles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool RenameTVFiles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SaveTVActors
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SaveTVCrew
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool FetchTVTechnicalInfo
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>Ticking or clearing "all images" ticks or clears the six more specific options with it.</summary>
        public bool DownloadAllTVImages
        {
            get => Get<bool>();
            set
            {
                if (Set(value))
                {
                    DownloadAllTVBackdrops = value;
                    DownloadAllTVBanners = value;
                    DownloadAllTVPosters = value;
                    DownloadAllTVSeasonPosters = value;
                    DownloadAllTVSeasonBackdrops = value;
                    DownloadAllTVSeasonBanners = value;
                }
            }
        }

        public bool DownloadAllTVPosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllTVBackdrops
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllTVBanners
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllTVSeasonPosters
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllTVSeasonBackdrops
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadAllTVSeasonBanners
        {
            get => Get<bool>();
            set => Set(value);
        }

        #endregion

        [RelayCommand]
        private void SetTVFolders()
        {
            IReadOnlyList<string>? folders = _interaction.EditFolders(movies: false);
            if (folders == null)
            {
                return;
            }

            Store.SetList("TVFolders", folders);
            Store.Save();
            LoadFolders();
            Messenger.Send(new TVFoldersChangedMessage());
        }

        private void LoadFolders()
        {
            TVFolders.Clear();
            foreach (string folder in Store.GetList("TVFolders"))
            {
                TVFolders.Add(folder);
            }
        }

        protected override void Reloaded() => LoadFolders();
    }
}
