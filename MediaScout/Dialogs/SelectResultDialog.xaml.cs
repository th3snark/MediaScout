using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MediaScout.Helpers;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class SelectResultDialog : Window
    {
        private readonly SelectResultViewModel _viewModel;
        private object? _contextMenuTarget;

        public SelectResultDialog(string searchObjectName, object[]? results, bool isMovieSelection, bool canUserSkip)
        {
            InitializeComponent();

            _viewModel = new SelectResultViewModel(searchObjectName, results, isMovieSelection, canUserSkip);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;

            ((MenuItem)((ContextMenu)Resources["cmSearchResult"]).Items[0]).Header = _viewModel.OpenOnlineHeader;
        }

        public DecisionType Decision => _viewModel.Decision;

        public object? Selected => _viewModel.Selected;

        private void lstMovies_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (_viewModel.SelectCommand.CanExecute(null))
            {
                _viewModel.SelectCommand.Execute(null);
            }
        }

        private void lstMovies_Loaded(object sender, RoutedEventArgs e) => _viewModel.IsLoading = false;

        private void SearchResultRow_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            _contextMenuTarget = (sender as FrameworkElement)?.DataContext;
        }

        private void miOpenOnline_Click(object sender, RoutedEventArgs e)
        {
            if (SelectResultViewModel.OnlineUrl(_contextMenuTarget) is string url)
            {
                WebLinkHelper.OpenUrl(url);
            }
        }
    }
}
