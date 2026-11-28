using System.Windows;
using System.Windows.Controls;
using MediaScout.Controls;

namespace MediaScout.Panels
{
    public partial class MediaListPanel : UserControl
    {
        // Shared by both MovieListPanel and TVShowListPanel, backed by MovieListViewModel or
        // TVShowListViewModel respectively - untyped since the two share no common shape.
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(object), typeof(MediaListPanel));

        public object ViewModel
        {
            get => GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        public MediaListPanel()
        {
            InitializeComponent();
        }

        public SearchTextBox SearchBox => txtSearch;
        public ListView ItemsListView => lstItems;
        public Button ProcessAllButton => btnProcessAll;
        public Button StripAllButton => btnStripAll;
        public Button FetchAllButton => btnFetchAll;
        public Button ReloadAllButton => btnReloadAll;
    }
}
