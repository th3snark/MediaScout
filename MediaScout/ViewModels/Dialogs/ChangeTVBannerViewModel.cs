using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Models.XML;
using MediaScout.Services;

namespace MediaScout.ViewModels.Dialogs
{
    /// <summary>Choose a banner for a TV show or season from what TVDB lists, or ask to download them all.</summary>
    public sealed partial class ChangeTVBannerViewModel : DialogViewModel
    {
        private readonly IPosterListService _posterList;
        private readonly string _tvShowId;
        private readonly int _seasonNumber;

        public ChangeTVBannerViewModel(string tvShowId, IPosterListService posterList, int seasonNumber = -1)
        {
            _tvShowId = tvShowId;
            _posterList = posterList;
            _seasonNumber = seasonNumber;
        }

        public System.Collections.ObjectModel.ObservableCollection<PosterXML> Banners { get; } = [];

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ChooseCommand))]
        public partial PosterXML? SelectedBanner { get; set; }

        /// <summary>"Loading..." while the banners come, then "No Banners Found" if there are none.</summary>
        [ObservableProperty]
        public partial string Status { get; set; } = "Loading...";

        [ObservableProperty]
        public partial bool IsStatusVisible { get; set; } = true;

        /// <summary>The banner chosen, or null when the dialog was closed another way.</summary>
        public PosterXML? ChosenBanner { get; private set; }

        /// <summary>True when "Download All" was pressed.</summary>
        public bool DownloadAllRequested { get; private set; }

        public async Task LoadAsync(CancellationToken cancellationToken)
        {
            try
            {
                PosterXML[]? found = await _posterList.GetTvBannersAsync(_tvShowId, _seasonNumber, cancellationToken);
                if (found == null || found.Length == 0)
                {
                    Status = "No Banners Found";
                    return;
                }

                IsStatusVisible = false;
                foreach (PosterXML banner in found)
                {
                    Banners.Add(banner);
                }

                SelectedBanner = Banners[0]; // the first one is offered, as the gallery always has
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The dialog was closed while the banners were still loading.
            }
        }

        [RelayCommand(CanExecute = nameof(CanChoose))]
        private void Choose()
        {
            ChosenBanner = SelectedBanner;
            Close(true);
        }

        private bool CanChoose() => SelectedBanner != null;

        [RelayCommand]
        private void Cancel() => Close(false);

        // Download All dismisses the dialog (a false result) and is told apart from Cancel by the flag.
        [RelayCommand]
        private void DownloadAll()
        {
            DownloadAllRequested = true;
            Close(false);
        }
    }
}
