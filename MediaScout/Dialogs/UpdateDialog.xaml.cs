using System.Windows;
using Velopack;
using MediaScout.Helpers;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    public partial class UpdateDialog : Window
    {
        private readonly UpdateViewModel _viewModel;

        public UpdateDialog() : this(null)
        {
        }

        public UpdateDialog(UpdateInfo? preloadedUpdateInfo)
        {
            InitializeComponent();

            _viewModel = new UpdateViewModel(
                new VelopackUpdateClient(),
                preloadedUpdateInfo == null ? null : new UpdateOffer(preloadedUpdateInfo.TargetFullRelease.Version.ToString(), preloadedUpdateInfo),
                question => Helpers.AppMessageBox.Show(this, question, Helpers.MessageCaptions.Update, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes,
                SettingsBackupHelper.SyncToCanonicalBackup);
            _viewModel.CloseRequested += _ => Close();
            DataContext = _viewModel;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e) => await _viewModel.LoadAsync();

        private void HandleLinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            WebLinkHelper.OpenUrl(e.Uri.ToString());
            e.Handled = true;
        }
    }
}
