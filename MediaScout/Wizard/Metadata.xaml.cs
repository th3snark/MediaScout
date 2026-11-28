using System.Windows;
using System.Windows.Controls;

namespace MediaScout.Wizard
{
    /// <summary>
    /// Interaction logic for Metadata.xaml
    /// </summary>
    public partial class Metadata : Page
    {
        public Metadata()
        {
            InitializeComponent();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e) => NavigationService.GoBack();

        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            Properties.Settings.Default.SaveXBMCMeta = chkSaveXBMCMeta.IsChecked!.Value;
            Properties.Settings.Default.SaveMyMoviesMeta = chkSaveMMMeta.IsChecked!.Value;
            Properties.Settings.Default.Save();
            NavigationService.Navigate(new ApiKeys());
        }
    }
}
