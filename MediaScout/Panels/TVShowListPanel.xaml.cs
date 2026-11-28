using System.Windows;
using System.Windows.Controls;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class TVShowListPanel : UserControl
    {
        // Deliberately separate from DataContext (which stays the raw TV shows collection so the
        // existing WPF "shared CollectionView CurrentItem" master-detail binding used by
        // TVShowDetailPanel/MediaListPanel keeps working unchanged) - see MovieListPanel's
        // identical ViewModel DP for the full rationale.
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(TVShowListViewModel), typeof(TVShowListPanel));

        public TVShowListViewModel ViewModel
        {
            get => (TVShowListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public TVShowListPanel()
        {
            InitializeComponent();
        }

        public Grid RootGrid => gridTVSeries;
        public MediaListPanel ListPanel => listPanel;

        public TVShowDetailPanel TVShowDetailPanel => tvShowDetailPanel;
        public TVShowSeasonsPanel TVShowSeasonsPanel => tvShowSeasonsPanel;
        public TVShowEpisodesPanel TVShowEpisodesPanel => tvShowEpisodesPanel;
    }
}
