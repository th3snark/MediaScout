using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class TVShowSeasonsPanel : UserControl
    {
        // Propagated from TVShowListPanel - see that class's ViewModel DP for why this is kept
        // separate from DataContext (which stays the selected TVShow for this panel's own bindings).
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(TVShowListViewModel), typeof(TVShowSeasonsPanel));

        public TVShowListViewModel ViewModel
        {
            get => (TVShowListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public TVShowSeasonsPanel()
        {
            InitializeComponent();
        }

        public Button BackButton => btnSeasonBack;

        public ImageUserControl SeasonBackdropImage => imgSeasonBackdrop;
        public ImageUserControl SeasonBannerImage => imgSeasonBanner;
        public ImageUserControl SeasonPosterImage => imgSeasonPoster;

        public Button ProcessAllButton => btnProcessAllSeasons;
        public Button StripAllButton => btnStripAllSeasons;
        public ListBox SeasonsListBox => lstSeasons;
        public DataGrid SeasonsDetailsGrid => dgSeasonsDetails;
    }
}
