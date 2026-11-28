using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.GUITypes;
using MediaScout.ViewModels.Dialogs;
using MediaScout.Models.XML;

namespace MediaScout
{
    /// <summary>
    /// Interaction logic for ProcessAllMoviesDialog.xaml
    /// </summary>
    public partial class ProcessAllMoviesDialog : Window
    {
        private readonly ProcessAllMoviesViewModel _viewModel;

        public ProcessAllMoviesDialog(ObservableCollection<Movie> movies, string language, ITMDBMetadataService tmdbService)
        {
            InitializeComponent();

            _viewModel = new ProcessAllMoviesViewModel(movies, language, tmdbService, Dispatcher);
            _viewModel.CloseRequested += result => DialogResult = result;
            _viewModel.PropertyChanged += (s, e) => ApplyProgress(e.PropertyName);
            DataContext = _viewModel;
        }

        public ObservableCollection<MoviesSearch> MovieSearchList => _viewModel.MovieSearchList;

        // The window's taskbar button mirrors the lookup: its progress, and the Pause / Play look of its thumbnail button.
        private void ApplyProgress(string? property)
        {
            switch (property)
            {
                case nameof(ProcessAllMoviesViewModel.ProgressValue):
                    TaskbarItemInfo.ProgressValue = _viewModel.ProgressValue;
                    break;

                case nameof(ProcessAllMoviesViewModel.ProgressState):
                    TaskbarItemInfo.ProgressState = _viewModel.ProgressState;
                    break;

                case nameof(ProcessAllMoviesViewModel.IsPaused):
                    PauseThumbButtonInfo.Description = _viewModel.IsPaused ? "Play" : "Pause";
                    PauseThumbButtonInfo.ImageSource = (BitmapImage)Resources[_viewModel.IsPaused ? "PlayImage" : "PauseImage"];
                    break;
            }
        }

        #region Window Routines

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await _viewModel.LoadAsync();

        private void Window_Closed(object sender, EventArgs e) => _viewModel.Stop();

        private void CancelThumbButtonInfo_Click(object sender, EventArgs e) => _viewModel.Stop();

        private void PauseThumbButtonInfo_Click(object sender, EventArgs e) => _viewModel.TogglePause();

        #endregion

        #region Search TextBox Routines

        private void SearchTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            Binding b = new("Movie.SearchTerm")
            {
                Mode = BindingMode.TwoWay
            };
            Controls.SearchTextBox stb = (Controls.SearchTextBox)sender;
            stb.SetBinding(Controls.SearchTextBox.TextProperty, b);
        }

        private void SearchTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            Binding b = new("Movie.Name");
            Controls.SearchTextBox stb = (Controls.SearchTextBox)sender;
            stb.SetBinding(Controls.SearchTextBox.TextProperty, b);
        }

        private async void SearchTextBox_Search(object sender, RoutedEventArgs e)
        {
            Controls.SearchTextBox stb = (Controls.SearchTextBox)sender;
            MoviesSearch ms = (MoviesSearch)stb.Tag;
            await _viewModel.SearchAsync(ms, stb.Text);
        }

        #endregion

        #region Result ComboBox Routines

        // A row's controls get their Tag (the row's MoviesSearch) from a binding, which can be applied after the control has
        // already raised its first change event (the combo box selects its first result as soon as its items are set), so a
        // missing Tag just means the row is not ready yet.
        private void ComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox cb = (ComboBox)sender;
            if (cb.Tag is MoviesSearch ms)
            {
                ms.SelectedMovieXML = cb.SelectedItem as MovieXML;
            }
        }

        private void ComboBox_LostFocus(object sender, RoutedEventArgs e)
        {
            ComboBox cb = (ComboBox)sender;
            if (cb.Tag is MoviesSearch ms)
            {
                ms.SetAttentionAndSkip();
            }
        }

        #endregion

        #region Year TextBox Routines

        private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (((TextBox)sender).Tag is MoviesSearch ms)
            {
                ms.SetAttentionAndSkip();
            }
        }

        #endregion
    }
}
