using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Extensions;
using MediaScout.MetadataService.TVDB.v4.Model;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ServiceTestWpfApp.ViewModel
{
    public partial class TvdbSeriesTabViewModel : ObservableObject
    {
        private const string SeasonType = "default";
        private const string Language = "eng";
        private const int DefaultDesiredPageSize = 20;

        private readonly ITVDBMetadataService _tvdbMetadataServiceV4;

        // TVDB's episodes endpoint pages server-side in fixed blocks of ~500 episodes -
        // far too coarse to be useful as a UI page size (most shows never exceed one
        // block, which is why paging looked broken: "next" always landed on an empty
        // block and never advanced). We buffer those raw blocks here and slice them
        // into the much smaller, user-configurable DesiredPageSize windows the UI
        // actually pages through, fetching another raw block only once the user pages
        // past what's already buffered.
        //
        // Series selection, page-size changes, and Next/Previous can all trigger a load
        // (e.g. a rapid double-click, or changing series right as a page-size edit
        // commits), so every access to the buffer below is serialized through
        // _pageLoadGate and stamped with a monotonic _loadToken - a load that gets
        // superseded before it's done fetching just becomes a no-op instead of
        // corrupting the buffer or clobbering a newer render.
        private readonly List<Episode> _bufferedEpisodes = [];
        private readonly SemaphoreSlim _pageLoadGate = new(1, 1);
        private int _nextRawPageIndex;
        private bool _hasReachedEndOfSeries;
        private long? _bufferedSeriesId;
        private int _loadToken;

        [ObservableProperty]
        private string _searchText = String.Empty;

        [ObservableProperty]
        private bool _isSearchBusy;

        [ObservableProperty]
        private TVDBSeriesViewModel? _selectedSeries;

        [ObservableProperty]
        private int _desiredPageSize = DefaultDesiredPageSize;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(PageNumber))]
        private int _currentPage;

        public int PageNumber => CurrentPage + 1;

        [ObservableProperty]
        private bool _isEpisodesBusy;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
        private bool _canGoToPreviousPage;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
        private bool _canGoToNextPage;

        public ObservableCollection<TVDBSeriesViewModel> SeriesResults { get; } = [];

        public ObservableCollection<TVDBEpisodeViewModel> Episodes { get; } = [];

        public TvdbSeriesTabViewModel(ITVDBMetadataService tvdbMetadataServiceV4)
        {
            _tvdbMetadataServiceV4 = tvdbMetadataServiceV4 ?? throw new ArgumentNullException(nameof(tvdbMetadataServiceV4));
        }

        [RelayCommand]
        private async Task Search()
        {
            var name = SearchText?.Trim();
            if (String.IsNullOrWhiteSpace(name))
            {
                return;
            }

            IsSearchBusy = true;
            try
            {
                var searchResultList = await _tvdbMetadataServiceV4.SearchAsync(name, "series");

                SeriesResults.Clear();
                SelectedSeries = null;

                foreach (var searchResult in searchResultList)
                {
                    SeriesResults.Add(new TVDBSeriesViewModel
                    {
                        Id = Convert.ToInt64(searchResult.TvdbId),
                        Image = searchResult.ImageUrl,
                        Overview = searchResult.Overview,
                        Name = searchResult.Name,
                        FirstAired = searchResult.Year.ToNullableDateTime(),
                    });
                }
            }
            finally
            {
                IsSearchBusy = false;
            }
        }

        partial void OnSelectedSeriesChanged(TVDBSeriesViewModel? value)
        {
            Episodes.Clear();
            CurrentPage = 0;
            CanGoToPreviousPage = false;
            CanGoToNextPage = false;

            if (value != null)
            {
                _ = ShowPageAsync(0);
            }
        }

        partial void OnDesiredPageSizeChanged(int value)
        {
            if (value < 1)
            {
                // Re-entrant: this converges immediately since the next call is already >= 1.
                DesiredPageSize = 1;
                return;
            }

            // The previous CurrentPage index was measured in the old page size, so it no
            // longer means anything - re-render from the start with the new window size.
            // Already-buffered raw episodes are reused as-is.
            if (SelectedSeries != null)
            {
                _ = ShowPageAsync(0);
            }
        }

        [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
        private Task NextPage() => ShowPageAsync(CurrentPage + 1);

        [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
        private Task PreviousPage() => ShowPageAsync(CurrentPage - 1);

        private async Task ShowPageAsync(int page)
        {
            var requestedSeries = SelectedSeries;
            if (requestedSeries == null || page < 0)
            {
                return;
            }

            var token = ++_loadToken;

            IsEpisodesBusy = true;
            await _pageLoadGate.WaitAsync();
            try
            {
                // Superseded by a newer request (double-click, or series/page-size changed
                // again) while we were waiting for exclusive access to the buffer.
                if (token != _loadToken || requestedSeries != SelectedSeries)
                {
                    return;
                }

                if (_bufferedSeriesId != requestedSeries.Id)
                {
                    _bufferedEpisodes.Clear();
                    _nextRawPageIndex = 0;
                    _hasReachedEndOfSeries = false;
                    _bufferedSeriesId = requestedSeries.Id;
                }

                var pageSize = Math.Max(1, DesiredPageSize);
                var startIndex = page * pageSize;
                var endIndexExclusive = startIndex + pageSize;

                // Buffer one episode past the window we need so we can tell, without an
                // extra round trip later, whether a "next" page actually exists.
                await EnsureBufferedThroughAsync(requestedSeries.Id, endIndexExclusive + 1);

                if (token != _loadToken || requestedSeries != SelectedSeries)
                {
                    return;
                }

                var windowEpisodes = _bufferedEpisodes.Skip(startIndex).Take(pageSize).ToList();

                if (windowEpisodes.Count == 0 && page > 0)
                {
                    // Overshot the last page: stay put and just close off further paging.
                    CanGoToNextPage = false;
                    return;
                }

                CurrentPage = page;

                Episodes.Clear();
                foreach (var episode in windowEpisodes)
                {
                    Episodes.Add(new TVDBEpisodeViewModel
                    {
                        Id = episode.Id,
                        Name = episode.Name,
                        Aired = episode.Aired.ToNullableDateTime(),
                        SeasonNumber = episode.SeasonNumber,
                        Number = episode.Number,
                        Image = episode.Image,
                        Overview = episode.Overview,
                    });
                }

                CanGoToPreviousPage = CurrentPage > 0;
                CanGoToNextPage = _bufferedEpisodes.Count > endIndexExclusive;
            }
            finally
            {
                _pageLoadGate.Release();

                if (token == _loadToken)
                {
                    IsEpisodesBusy = false;
                }
            }
        }

        private async Task EnsureBufferedThroughAsync(long seriesId, int targetCount)
        {
            while (_bufferedEpisodes.Count < targetCount && !_hasReachedEndOfSeries)
            {
                var seriesEpisodes = await _tvdbMetadataServiceV4.GetSeriesEpisodesByIdAndLanguageAsync(
                   seriesId.ToString(), SeasonType, Language, _nextRawPageIndex);

                var fetched = seriesEpisodes?.Episodes?.ToList() ?? [];

                if (fetched.Count == 0)
                {
                    _hasReachedEndOfSeries = true;
                }
                else
                {
                    _bufferedEpisodes.AddRange(fetched);
                    _nextRawPageIndex++;
                }
            }
        }
    }
}
