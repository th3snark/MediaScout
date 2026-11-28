using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>The Service Authentication panel: the TMDB, TVDB and OpenSubtitles credentials, testing each, and the restart that applies a change.</summary>
    public sealed partial class ServiceAuthenticationSettingsViewModel : SettingsPanelViewModel
    {
        private const string GuideRoot = "https://mediascout.e2e4.co.uk/documentation/api-keys/";

        private readonly ISettingsInteraction _interaction;
        private readonly IServiceCredentialTester _tester;
        private string _savedTmdbToken = string.Empty;
        private string _savedTvdbApiKey = string.Empty;
        private string _savedTvdbPin = string.Empty;
        private string _savedOpenSubtitlesUsername = string.Empty;
        private string _savedOpenSubtitlesPassword = string.Empty;

        public ServiceAuthenticationSettingsViewModel(ISettingsStore store, IMessenger messenger, ISettingsInteraction interaction, IServiceCredentialTester tester)
            : base(store, messenger)
        {
            _interaction = interaction;
            _tester = tester;
            RememberKeys();
        }

        public string TMDBAuthToken
        {
            get => Get<string?>() ?? string.Empty;
            set => ChangeKey(value);
        }

        public string TVDBApiKey
        {
            get => Get<string?>() ?? string.Empty;
            set => ChangeKey(value);
        }

        public string TVDBPin
        {
            get => Get<string?>() ?? string.Empty;
            set => ChangeKey(value);
        }

        /// <summary>The user's own OpenSubtitles account. MediaScout carries one application key; each user signs in instead of entering a key.</summary>
        public string OpenSubtitlesUsername
        {
            get => Get<string?>() ?? string.Empty;
            set => ChangeKey(value);
        }

        /// <summary>The OpenSubtitles password, kept encrypted for the signed-in Windows user in the saved setting.</summary>
        public string OpenSubtitlesPassword
        {
            get => SecretProtector.Unprotect(Get<string?>());
            set
            {
                if (value != OpenSubtitlesPassword)
                {
                    ChangeKey(SecretProtector.Protect(value));
                }
            }
        }

        /// <summary>False in a build without an OpenSubtitles application key (one built from source): external subtitles cannot work there.</summary>
        public bool IsOpenSubtitlesAvailable => OpenSubtitlesAccess.Available;

        /// <summary>Whether the keys are shown as typed rather than masked; never saved.</summary>
        [ObservableProperty]
        public partial bool ShowAllKeys { get; set; }

        /// <summary>True once a key differs from what it was when the dialog opened: the running application only reads them at start-up.</summary>
        public bool IsRestartRequired =>
            TMDBAuthToken != _savedTmdbToken || TVDBApiKey != _savedTvdbApiKey || TVDBPin != _savedTvdbPin
            || OpenSubtitlesUsername != _savedOpenSubtitlesUsername || OpenSubtitlesPassword != _savedOpenSubtitlesPassword;

        [ObservableProperty]
        public partial string TMDBTestResult { get; set; } = string.Empty;

        /// <summary>True when the last test passed, false when it failed, null before one has run or while it is running.</summary>
        [ObservableProperty]
        public partial bool? TMDBTestSucceeded { get; set; }

        [ObservableProperty]
        public partial string TVDBTestResult { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool? TVDBTestSucceeded { get; set; }

        [ObservableProperty]
        public partial string OpenSubtitlesTestResult { get; set; } = string.Empty;

        [ObservableProperty]
        public partial bool? OpenSubtitlesTestSucceeded { get; set; }

        [RelayCommand]
        private async Task TestTMDB()
        {
            TMDBTestSucceeded = null;
            TMDBTestResult = "Testing...";
            (bool success, string message) = await _tester.TestTMDBAsync(TMDBAuthToken);
            TMDBTestResult = message;
            TMDBTestSucceeded = success;
        }

        [RelayCommand]
        private async Task TestTVDB()
        {
            TVDBTestSucceeded = null;
            TVDBTestResult = "Testing...";
            (bool success, string message) = await _tester.TestTVDBAsync(TVDBApiKey, TVDBPin);
            TVDBTestResult = message;
            TVDBTestSucceeded = success;
        }

        [RelayCommand]
        private async Task TestOpenSubtitles()
        {
            OpenSubtitlesTestSucceeded = null;
            OpenSubtitlesTestResult = "Testing...";
            (bool success, string message) = await _tester.TestOpenSubtitlesAsync(OpenSubtitlesUsername, OpenSubtitlesPassword);
            OpenSubtitlesTestResult = message;
            OpenSubtitlesTestSucceeded = success;
        }

        [RelayCommand]
        private void OpenTMDBGuide() => _interaction.OpenUrl(GuideRoot + "#tmdb");

        [RelayCommand]
        private void OpenTVDBGuide() => _interaction.OpenUrl(GuideRoot + "#tvdb");

        [RelayCommand]
        private void OpenOpenSubtitlesGuide() => _interaction.OpenUrl(GuideRoot + "#opensubtitles");

        [RelayCommand]
        private void OpenOpenSubtitlesSignUp() => _interaction.OpenUrl(OpenSubtitlesAccess.SignUpUrl);

        [RelayCommand]
        private void OpenOpenSubtitlesSite() => _interaction.OpenUrl(OpenSubtitlesAccess.SiteUrl);

        [RelayCommand(CanExecute = nameof(IsRestartRequired))]
        private void RestartNow() => _interaction.RestartApplication();

        // A key saves as it is typed (there is no lost-focus step for a masked box), and changes the restart button.
        private void ChangeKey(string? value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (Set(value ?? string.Empty, name))
            {
                OnPropertyChanged(nameof(IsRestartRequired));
                RestartNowCommand.NotifyCanExecuteChanged();
            }
        }

        // After a Reset or a preset the keys shown are the baseline again, as when the dialog first opened.
        protected override void Reloaded()
        {
            RememberKeys();
            RestartNowCommand.NotifyCanExecuteChanged();
        }

        private void RememberKeys()
        {
            _savedTmdbToken = TMDBAuthToken;
            _savedTvdbApiKey = TVDBApiKey;
            _savedTvdbPin = TVDBPin;
            _savedOpenSubtitlesUsername = OpenSubtitlesUsername;
            _savedOpenSubtitlesPassword = OpenSubtitlesPassword;
        }
    }
}
