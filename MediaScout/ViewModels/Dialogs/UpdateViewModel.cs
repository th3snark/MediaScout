using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Helpers;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Checks for a newer release (or shows one already found at start-up) and, on request, downloads and installs it.</summary>
    public sealed partial class UpdateViewModel : DialogViewModel
    {
        private readonly IUpdateClient _client;
        private readonly Func<string, bool> _confirmInstall;
        private readonly Action _beforeRestart;
        private UpdateOffer? _offer;

        /// <param name="preloaded">An update the start-up check already found, shown without checking again.</param>
        /// <param name="confirmInstall">Asks whether to download and install now (given the question).</param>
        /// <param name="beforeRestart">Runs just before the process is replaced, to flush anything that would otherwise be lost.</param>
        public UpdateViewModel(IUpdateClient client, UpdateOffer? preloaded, Func<string, bool> confirmInstall, Action beforeRestart)
        {
            _client = client;
            _offer = preloaded;
            _confirmInstall = confirmInstall;
            _beforeRestart = beforeRestart;
            Status = "Checking for updates...";
        }

        [ObservableProperty]
        public partial string Status { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
        public partial bool IsUpdateAvailable { get; set; }

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(InstallCommand))]
        [NotifyCanExecuteChangedFor(nameof(CloseCommand))]
        public partial bool IsBusy { get; set; }

        [ObservableProperty]
        public partial bool ShowProgress { get; set; }

        [ObservableProperty]
        public partial double Progress { get; set; }

        /// <summary>Shows the update found at start-up, or checks for one.</summary>
        public async Task LoadAsync()
        {
            if (_offer != null)
            {
                ShowUpdateAvailable(_offer);
                return;
            }

            await CheckForUpdatesAsync();
        }

        private async Task CheckForUpdatesAsync()
        {
            Status = "Checking for updates...";
            IsUpdateAvailable = false;

            if (!_client.IsInstalled)
            {
                Status = "Checking for updates isn't available outside an installed copy of MediaScout.";
                return;
            }

            try
            {
                UpdateOffer? offer = await _client.CheckForUpdatesAsync();
                if (offer == null)
                {
                    Status = string.Format("You're running the latest version (v{0}).", _client.CurrentVersion);
                }
                else
                {
                    _offer = offer;
                    ShowUpdateAvailable(offer);
                }
            }
            catch (Exception ex)
            {
                Status = "Could not check for updates: " + ex.Message;
            }
        }

        private void ShowUpdateAvailable(UpdateOffer offer)
        {
            Status = string.Format("Version {0} is available (you have v{1}).", offer.Version, _client.CurrentVersion);
            IsUpdateAvailable = true;
        }

        [RelayCommand(CanExecute = nameof(CanInstall))]
        private async Task Install()
        {
            if (_offer == null)
            {
                return;
            }

            if (!_confirmInstall(string.Format("Download and install version {0} now? MediaScout will restart to apply it.", _offer.Version)))
            {
                return;
            }

            IsBusy = true;
            Progress = 0;
            ShowProgress = true;
            Status = "Downloading update...";

            try
            {
                await _client.DownloadAsync(_offer, percent => Progress = percent);
                Status = "Restarting to install the update...";

                // ApplyUpdatesAndRestart exits/relaunches the process itself, bypassing the normal WPF OnExit pipeline, so
                // flush settings explicitly first.
                _beforeRestart();
                _client.ApplyAndRestart(_offer);
            }
            catch (Exception ex)
            {
                ShowProgress = false;
                IsBusy = false;
                Status = "Update failed: " + ex.Message;
            }
        }

        private bool CanInstall() => IsUpdateAvailable && !IsBusy;

        [RelayCommand(CanExecute = nameof(CanClose))]
        private void Close() => Close(null);

        // Not while a download is under way.
        private bool CanClose() => !IsBusy;
    }
}
