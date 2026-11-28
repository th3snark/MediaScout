using System;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Subtitles panel: which subtitle files are recognised, whether and in which languages they are downloaded, and where they are saved.</summary>
    public sealed partial class SubtitlesSettingsViewModel : SettingsPanelViewModel
    {
        private const string CustomFolder = "CustomFolder";
        private const string LanguageCodesGuide = "https://mediascout.e2e4.co.uk/documentation/subtitle-languages/";

        private readonly ISettingsInteraction _interaction;

        public SubtitlesSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction)
            : base(store, messenger)
        {
            _interaction = interaction;
        }

        /// <summary>The 10 most commonly requested subtitle languages, by ISO 639-1 code: enough to help pick a real code ("pt", not "por"), short enough for a tool tip that cannot be scrolled.</summary>
        private static readonly string[] CommonLanguageCodes = ["en", "es", "fr", "de", "it", "pt", "ru", "zh", "ja", "ko"];

        /// <summary>The help shown over the Languages box.</summary>
        public static string LanguageReferenceText => "ISO 639-1 language codes to search for (e.g. en,fr,de) - separate with a comma." +
            Environment.NewLine + Environment.NewLine +
            "10 most common:" + Environment.NewLine +
            string.Join(Environment.NewLine, CommonLanguageCodes.Select(code => $"{code}  {Iso639LanguageCodes.NamesByCode[code]}"));

        /// <summary>The extensions recognised as subtitle files, separated by semicolons.</summary>
        public string AllowedSubtitles
        {
            get => GetText();
            set => SetText(value);
        }

        public bool DownloadMovieSubtitles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadTVSubtitles
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>ISO 639-1 codes separated by commas, e.g. "en,fr".</summary>
        public string SubtitleLanguages
        {
            get => GetText();
            set => SetText(value);
        }

        /// <summary>Names the codes in the Languages box that are not real ISO 639-1 codes, or is empty when all are.</summary>
        public string SubtitleLanguagesValidation
        {
            get
            {
                string[] unrecognized = SubtitleLanguages
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(code => !Iso639LanguageCodes.NamesByCode.ContainsKey(code))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                return unrecognized.Length == 0 ? string.Empty : $"Not a recognized ISO 639-1 code: {string.Join(", ", unrecognized)}";
            }
        }

        public bool DownloadForcedSubtitles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool DownloadSdhSubtitles
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool AutoSelectSubtitle
        {
            get => Get<bool>();
            set => Set(value);
        }

        public bool SubtitleExcludeMachineTranslated
        {
            get => Get<bool>();
            set => Set(value);
        }

        /// <summary>"NextToVideo" or "CustomFolder".</summary>
        public string SubtitleStorageLocation
        {
            get => Get<string>();
            set
            {
                if (!string.IsNullOrEmpty(value) && Set(value))
                {
                    OnPropertyChanged(nameof(IsCustomFolderSelected));
                }
            }
        }

        /// <summary>The folder picker and its compatibility warning only matter once Custom Folder is chosen.</summary>
        public bool IsCustomFolderSelected => SubtitleStorageLocation == CustomFolder;

        public string CustomSubtitleFolder
        {
            get => Get<string>() ?? string.Empty;
            set => Set(value);
        }

        [RelayCommand]
        private void BrowseCustomSubtitleFolder()
        {
            string start = Directory.Exists(CustomSubtitleFolder) ? CustomSubtitleFolder : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string? picked = _interaction.BrowseForFolder("Select Custom Subtitle Folder", start);
            if (picked != null)
            {
                CustomSubtitleFolder = picked;
            }
        }

        [RelayCommand]
        private void OpenCustomSubtitleFolder() => _interaction.OpenFolder(CustomSubtitleFolder);

        [RelayCommand]
        private void OpenLanguageCodesGuide() => _interaction.OpenUrl(LanguageCodesGuide);

        [RelayCommand]
        private void OpenOpenSubtitlesSite() => _interaction.OpenUrl(Helpers.OpenSubtitlesAccess.SiteUrl);

        protected override void TextEdited(string name, string text)
        {
            if (name == nameof(SubtitleLanguages))
            {
                OnPropertyChanged(nameof(SubtitleLanguagesValidation));
            }
        }
    }
}
