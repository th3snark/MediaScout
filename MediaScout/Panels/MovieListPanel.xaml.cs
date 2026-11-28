using System.Windows;
using System.Windows.Controls;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class MovieListPanel : UserControl
    {
        // Deliberately separate from DataContext (which stays the raw movies collection so the
        // existing WPF "shared CollectionView CurrentItem" master-detail binding used by
        // MovieDetailPanel/MediaListPanel keeps working unchanged) - this DP is how the new
        // MovieListViewModel's commands/navigation state reach this panel and its children.
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MovieListViewModel), typeof(MovieListPanel));

        public MovieListViewModel ViewModel
        {
            get => (MovieListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public MovieListPanel()
        {
            InitializeComponent();
        }

        public Grid RootGrid => gridMovies;
        public MediaListPanel ListPanel => listPanel;

        public MovieDetailPanel MovieDetailPanel => movieDetailPanel;
        public MovieFilePanel MovieFilePanel => movieFilePanel;
    }
}
