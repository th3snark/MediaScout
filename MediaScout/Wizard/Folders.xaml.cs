using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace MediaScout.Wizard
{
    public partial class Folders : Page
    {
        public Folders()
        {
            InitializeComponent();
        }

        #region Sets the TV Folders

        private void SetTVFoldersButton_Click(object sender, RoutedEventArgs e)
        {
            FoldersDialog foldersDialog = new(false)
            {
                Owner = Parent as NavigationWindow,
            };

            if (foldersDialog.ShowDialog() == true)
            {
                if (Properties.Settings.Default.TVFolders == null)
                {
                    Properties.Settings.Default.TVFolders = [];
                }
                else
                {
                    Properties.Settings.Default.TVFolders.Clear();
                }

                foreach (string dir in foldersDialog.Folders)
                {
                    Properties.Settings.Default.TVFolders.Add(dir);
                }

                Properties.Settings.Default.Save();
                Helpers.SettingsBackupHelper.SyncToCanonicalBackup();
            }
        }

        #endregion

        #region Sets the Movie Folders

        private void SetMovieFoldersButton_Click(object sender, RoutedEventArgs e)
        {
            FoldersDialog foldersDialog = new(true)
            {
                Owner = this.Parent as NavigationWindow,
            };


            if (foldersDialog.ShowDialog() == true)
            {
                if (Properties.Settings.Default.MovieFolders == null)
                {
                    Properties.Settings.Default.MovieFolders = [];
                }
                else
                {
                    Properties.Settings.Default.MovieFolders.Clear();
                }

                foreach (string dir in foldersDialog.Folders)
                {
                    Properties.Settings.Default.MovieFolders.Add(dir);
                }

                Properties.Settings.Default.Save();
                Helpers.SettingsBackupHelper.SyncToCanonicalBackup();
            }
        }

        #endregion

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            Metadata metadata = new();
            NavigationService.Navigate(metadata);
        }
    }
}
