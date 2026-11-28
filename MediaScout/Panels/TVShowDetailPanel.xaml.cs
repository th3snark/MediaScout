using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class TVShowDetailPanel : UserControl
    {
        // Propagated from TVShowListPanel - see that class's ViewModel DP for why this is kept
        // separate from DataContext (which stays the selected TVShow for this panel's own bindings).
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(TVShowListViewModel), typeof(TVShowDetailPanel));

        public TVShowListViewModel ViewModel
        {
            get => (TVShowListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public TVShowDetailPanel()
        {
            InitializeComponent();
        }

        public ImageUserControl TVBackdropImage => imgTVBackdrop;
        public ImageUserControl TVBannerImage => imgTVBanner;
        public ImageUserControl TVPosterImage => imgTVPoster;

        public ListBox GenreListBox => lstTVShowGenre;
        public ListBox NetworkListBox => lstTVShowNetwork;
        public ListBox ActorsListBox => lstTVActors;
        public ListBox CrewListBox => lstTVCrew;
    }
}
