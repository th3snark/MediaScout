using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;
using MediaScout.GUITypes;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class MovieFilePanel : UserControl
    {
        // Propagated from MovieListPanel - see that class's ViewModel DP for why this is kept
        // separate from DataContext (which stays the selected Movie for this panel's own bindings).
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MovieListViewModel), typeof(MovieFilePanel));

        public MovieListViewModel ViewModel
        {
            get => (MovieListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public MovieFilePanel()
        {
            InitializeComponent();
        }

        public Button BackButton => btnMovieFileBack;

        public ImageUserControl MovieFileBackdropImage => imgMovieFileBackdrop;
        public ImageUserControl MovieFilePosterImage => imgMovieFilePoster;

        public Button ProcessAllButton => btnProcessAllMovieFiles;
        public Button StripAllButton => btnStripAllMovieFiles;
        public ListBox MovieFilesListBox => lstMovieFiles;
        public DataGrid MovieFilesDetailsGrid => dgMovieFilesDetails;

        // Lazily kicks off the SubtitleHash read for a row the DataGrid actually realizes - a
        // Collapsed grid (the gallery/Details toggle - see ApplyGalleryViewMode) never raises
        // LoadingRow at all, so this only does work while Details view is actually being shown, and
        // only for rows scrolled into view, not the movie's whole file collection at once. Fire-and-
        // forget: SubtitleHash's own PropertyChanged is what updates the (usually hidden) grid cell
        // once the read completes.
        private void dgMovieFilesDetails_LoadingRow(object sender, DataGridRowEventArgs e)
        {
            if (e.Row.Item is MovieFile movieFile)
            {
                _ = movieFile.EnsureSubtitleHashComputedAsync();
            }
        }
    }
}
