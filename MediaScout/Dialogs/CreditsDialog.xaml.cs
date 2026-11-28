using System.Windows;
using MediaScout.Helpers;

namespace MediaScout
{
    public partial class CreditsDialog : Window
    {
        public CreditsDialog()
        {
            InitializeComponent();
        }

        private void btnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void HandleLinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            string navigateUri = e.Uri.ToString();
            WebLinkHelper.OpenUrl(navigateUri);
            e.Handled = true;
        }
    }
}
