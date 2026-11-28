using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class MovieDetailPanel : UserControl
    {
        // Propagated from MovieListPanel - see that class's ViewModel DP for why this is kept
        // separate from DataContext (which stays the selected Movie for this panel's own bindings).
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MovieListViewModel), typeof(MovieDetailPanel));

        public MovieListViewModel ViewModel
        {
            get => (MovieListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public MovieDetailPanel()
        {
            InitializeComponent();
        }

        public ImageUserControl MovieBackdropImage => imgMovieBackdrop;
        public ImageUserControl MoviePosterImage => imgMoviePoster;

        public ListBox GenreListBox => lstMovieGenre;
        public ListBox StudioListBox => lstMovieStudio;
        public ListBox ActorsListBox => lstMovieActors;
        public ListBox CrewListBox => lstMovieCrew;
    }
}
