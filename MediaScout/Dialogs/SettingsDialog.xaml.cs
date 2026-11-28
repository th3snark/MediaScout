
using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Services;
using MediaScout.ViewModels.Settings;

namespace MediaScout
{
    /// <summary>The Settings dialog. Each tab is a panel whose DataContext is its view model; <see cref="SettingsDialogViewModel"/> holds them and how they affect each other.</summary>
    public partial class SettingsDialog : Window
    {
        private readonly SettingsDialogViewModel _viewModel;

        public SettingsDialog(MainWindow owner, IMessenger messenger)
        {
            InitializeComponent();

            _viewModel = new SettingsDialogViewModel(
                new UserSettingsStore(), messenger, owner, new SettingsInteraction(this),
                new ServiceCredentialTester(), new PresetService(), Helpers.SettingsBackupHelper.SyncToCanonicalBackup);

            generalPanel.DataContext = _viewModel.General;
            metadataPanel.DataContext = _viewModel.Metadata;
            moviesPanel.DataContext = _viewModel.Movies;
            tvShowsPanel.DataContext = _viewModel.TVShows;
            folderMonitoringPanel.DataContext = _viewModel.FolderMonitoring;
            serviceAuthenticationPanel.DataContext = _viewModel.ServiceAuthentication;
            subtitlesPanel.DataContext = _viewModel.Subtitles;
            cachePanel.DataContext = _viewModel.Cache;
            transcriptPanel.DataContext = _viewModel.Transcript;
            presetsPanel.DataContext = _viewModel.Presets;
        }

        // The dialog is taller than a small or scaled display's work area (the Close button is on its last row), so
        // shrink it to fit and nudge it fully on screen rather than let the bottom run off the edge.
        private void Window_Loaded(object sender, RoutedEventArgs e) => Helpers.WindowPlacementHelper.KeepOnScreen(this);

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e) => _viewModel.Closing();
    }
}
