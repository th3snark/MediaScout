using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.Model;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace ServiceTestWpfApp.ViewModel
{
    public partial class TmdbTvShowsTabViewModel : ObservableObject
    {
        private readonly ITMDBMetadataService _tmdbMetadataService;

        [ObservableProperty]
        private string _searchText = String.Empty;

        [ObservableProperty]
        private bool _isBusy;

        public ObservableCollection<TVShowSummary> Results { get; } = [];

        public TmdbTvShowsTabViewModel(ITMDBMetadataService tmdbMetadataService)
        {
            _tmdbMetadataService = tmdbMetadataService ?? throw new ArgumentNullException(nameof(tmdbMetadataService));
        }

        [RelayCommand]
        private async Task Search()
        {
            var query = SearchText?.Trim();
            if (String.IsNullOrWhiteSpace(query))
            {
                return;
            }

            IsBusy = true;
            try
            {
                var page = await _tmdbMetadataService.SearchTVShowAsync(query);

                Results.Clear();
                foreach (var tvShowSummary in page.Results)
                {
                    Results.Add(tvShowSummary);
                }
            }
            finally
            {
                IsBusy = false;
            }
        }
    }
}
