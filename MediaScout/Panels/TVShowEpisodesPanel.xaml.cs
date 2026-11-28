using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;
using MediaScout.GUITypes;
using MediaScout.ViewModels;

namespace MediaScout.Panels
{
    public partial class TVShowEpisodesPanel : UserControl
    {
        // Propagated from TVShowListPanel - see that class's ViewModel DP for why this is kept
        // separate from DataContext (which stays the selected Season for this panel's own bindings).
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(TVShowListViewModel), typeof(TVShowEpisodesPanel));

        public TVShowListViewModel ViewModel
        {
            get => (TVShowListViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public TVShowEpisodesPanel()
        {
            InitializeComponent();
        }

        public Button BackButton => btnEpisodesBack;

        public ImageUserControl EpisodePosterImage => imgEpisodePoster;

        public Button ProcessAllButton => btnProcessAllEpisodes;
        public Button StripAllButton => btnStripAllEpisodes;
        public ListBox EpisodesListBox => lstEpisodes;
        public DataGrid EpisodesDetailsGrid => dgEpisodesDetails;

        // Lazily kicks off the SubtitleHash read for a row the DataGrid actually realizes - see
        // MovieFilePanel's matching handler for why this only runs while Details view is shown, and
        // only for rows scrolled into view.
        private void dgEpisodesDetails_LoadingRow(object sender, DataGridRowEventArgs e)
        {
            if (e.Row.Item is Episode episode)
            {
                _ = episode.EnsureSubtitleHashComputedAsync();
            }
        }
    }
}
