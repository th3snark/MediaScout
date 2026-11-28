using System.Windows;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class MetadataServicesDialog : Window
    {
        private readonly MetadataServicesViewModel _viewModel;

        public MetadataServicesDialog(ITMDBMetadataService tmdbMetadataService, ITVDBMetadataService tvdbMetadataService)
        {
            InitializeComponent();

            _viewModel = new MetadataServicesViewModel(tmdbMetadataService, tvdbMetadataService);
            DataContext = _viewModel;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await _viewModel.CheckAllAsync();

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();
    }
}
