using System.Threading;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Input;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using MediaScout.Services;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    /// <summary>Choose a TV banner; the choosing lives in <see cref="ChangeTVBannerViewModel"/>, which is the dialog's DataContext.</summary>
    public partial class ChangeTVBannerDialog : Window
    {
        private readonly ChangeTVBannerViewModel _viewModel;
        private readonly CancellationTokenSource _closing = new();

        public ChangeTVBannerDialog(string tvShowID, IPosterListService posterList, int seasonNumber = -1)
        {
            InitializeComponent();

            _viewModel = new ChangeTVBannerViewModel(tvShowID, posterList, seasonNumber);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
            Closed += (_, _) => _closing.Cancel();
            Loaded += (_, _) => Helpers.WindowPlacementHelper.KeepOnScreen(this);
        }

        public bool DownloadAll => _viewModel.DownloadAllRequested;

        public PosterXML? SelectedPoster => _viewModel.ChosenBanner;

        private async void lstPosters_Loaded(object sender, RoutedEventArgs e) => await _viewModel.LoadAsync(_closing.Token);

        private void lstPosters_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.ChooseCommand.CanExecute(null))
            {
                _viewModel.ChooseCommand.Execute(null);
            }
        }

        private void HandleLinkClick(object sender, RoutedEventArgs e)
        {
            Hyperlink hyperlink = (Hyperlink)sender;
            WebLinkHelper.OpenUrl(hyperlink.NavigateUri.ToString());
            e.Handled = true;
        }
    }
}
