using System.Windows;
using System.Windows.Controls;
using MediaScout.Helpers;

namespace MediaScout.Wizard
{
    /// <summary>
    /// Final, optional step of the first-run wizard. Uses the shared
    /// MediaScout.Controls.RevealableSecretUserControl (also used by SettingsDialog's Service
    /// Authentication tab) for masked/revealable key entry, but stays lean - no per-service
    /// GroupBoxes, explanation text, or Test Connection buttons, since this step's job is quick
    /// optional entry; full validation lives in Settings.
    /// </summary>
    public partial class ApiKeys : Page
    {
        public ApiKeys()
        {
            InitializeComponent();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e) => NavigationService.GoBack();

        private void chkShowTMDBAuthToken_Checked(object sender, RoutedEventArgs e)
        {
            secretTMDBAuthToken.IsRevealed = chkShowTMDBAuthToken.IsChecked == true;
        }

        private void chkShowTVDBApiKey_Checked(object sender, RoutedEventArgs e)
        {
            secretTVDBApiKey.IsRevealed = chkShowTVDBApiKey.IsChecked == true;
        }

        private void chkShowTVDBPin_Checked(object sender, RoutedEventArgs e)
        {
            secretTVDBPin.IsRevealed = chkShowTVDBPin.IsChecked == true;
        }

        private void chkShowOpenSubtitlesPassword_Checked(object sender, RoutedEventArgs e)
        {
            secretOpenSubtitlesPassword.IsRevealed = chkShowOpenSubtitlesPassword.IsChecked == true;
        }

        private void FinishButton_Click(object sender, RoutedEventArgs e)
        {
            string tmdbAuthToken = secretTMDBAuthToken.Value;
            string tvdbApiKey = secretTVDBApiKey.Value;
            string tvdbPin = secretTVDBPin.Value;
            string openSubtitlesUsername = txtOpenSubtitlesUsername.Text.Trim();
            string openSubtitlesPassword = secretOpenSubtitlesPassword.Value;

            Properties.Settings.Default.TMDBAuthToken = tmdbAuthToken;
            Properties.Settings.Default.TVDBApiKey = tvdbApiKey;
            Properties.Settings.Default.TVDBPin = tvdbPin;
            Properties.Settings.Default.OpenSubtitlesUsername = openSubtitlesUsername;
            Properties.Settings.Default.OpenSubtitlesPassword = SecretProtector.Protect(openSubtitlesPassword);
            // Saved here too: on the restart path nothing else saves it, so the restarted app would show this wizard again.
            Properties.Settings.Default.FirstRun = false;
            Properties.Settings.Default.Save();
            SettingsBackupHelper.SyncToCanonicalBackup();

            bool anyKeyEntered = !string.IsNullOrWhiteSpace(tmdbAuthToken)
                || !string.IsNullOrWhiteSpace(tvdbApiKey)
                || !string.IsNullOrWhiteSpace(openSubtitlesUsername);

            if (anyKeyEntered)
            {
                // The main window hasn't been shown yet at this point in MediaScoutApp.OnStartup, so
                // restarting now (rather than setting DialogResult and letting startup continue) is
                // the lowest-friction way for a just-entered key to be active by the time the user
                // actually sees the app - not the SettingsDialog restart-banner pattern.
                AppRestartHelper.RestartNow();
            }
            else
            {
                (this.Parent as Window)!.DialogResult = true;
            }
        }
    }
}
