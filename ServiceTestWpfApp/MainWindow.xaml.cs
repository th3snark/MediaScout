using ServiceTestWpfApp.Extensions;
using ServiceTestWpfApp.ViewModel;
using System;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace ServiceTestWpfApp
{
    public partial class MainWindow : Window
    {
        private readonly MainWindowViewModel _mainWindowViewModel;

        public MainWindow(MainWindowViewModel mainWindowViewModel)
        {
            InitializeComponent();

            _mainWindowViewModel = mainWindowViewModel;
            DataContext = _mainWindowViewModel;

            _mainWindowViewModel.TmdbMovies.Results.CollectionChanged += (_, e) => ScrollToTopOnAdd(TmdbMovieListBox, e);
            _mainWindowViewModel.TmdbTvShows.Results.CollectionChanged += (_, e) => ScrollToTopOnAdd(TmdbTVShowListBox, e);
            _mainWindowViewModel.TvdbSeries.SeriesResults.CollectionChanged += (_, e) => ScrollToTopOnAdd(TvdbTVSeriesListBox, e);
            _mainWindowViewModel.TvdbSeries.Episodes.CollectionChanged += (_, e) => OnEpisodesCollectionChanged(TvdbTVEpisodesListBox, e);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            TmdbMovieSearchTextBox.Focus();
        }

        private static void ScrollToTopOnAdd(ListBox listBox, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                listBox.ScrollToTop();
            }
        }

        // Every episode-list refresh (selecting a series, changing the page size, or
        // paging Next/Previous) goes through the same Clear()-then-N-Adds sequence.
        // Only the first Add in that burst starts at index 0, so it's the one moment
        // to scroll to top and move focus onto the freshly-loaded first row.
        private static void OnEpisodesCollectionChanged(ListBox listBox, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action != NotifyCollectionChangedAction.Add || e.NewStartingIndex != 0)
            {
                return;
            }

            listBox.ScrollToTop();

            // The container for the new first item may not be realized yet immediately
            // after Add on a virtualized ListBox - defer the focus call past layout.
            listBox.Dispatcher.BeginInvoke(new Action(() =>
            {
                listBox.UpdateLayout();
                if (listBox.ItemContainerGenerator.ContainerFromIndex(0) is ListBoxItem container)
                {
                    container.Focus();
                }
            }), DispatcherPriority.Loaded);
        }
    }
}
