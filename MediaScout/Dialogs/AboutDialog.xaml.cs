using System;
using System.Windows;
using MediaScout.Helpers;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    /// <summary>
    /// Interaction logic for About.xaml
    /// </summary>
    public partial class AboutDialog : Window
    {
        private bool _closeStoryBoardCompleted = false;

        public AboutDialog(bool isSplash)
        {
            InitializeComponent();

            AboutViewModel viewModel = new(isSplash, System.Reflection.Assembly.GetExecutingAssembly().GetName().Version!);
            viewModel.CloseRequested += result =>
            {
                if (result == null)
                {
                    Close();
                }
                else
                {
                    DialogResult = result;
                }
            };
            DataContext = viewModel;
        }

        private void WindowFadeOut_Completed(object sender, EventArgs e)
        {
            _closeStoryBoardCompleted = true;
            Close();
        }

        private void Splash_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_closeStoryBoardCompleted)
            {
                System.Windows.Media.Animation.Storyboard WindowFadeOut = (System.Windows.Media.Animation.Storyboard)FindResource("WindowFadeOut");
                WindowFadeOut.Begin();
                e.Cancel = true;
            }
        }

        #region Hyperlink Click

        private void HandleLinkClick(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            string navigateUri = e.Uri.ToString();
            WebLinkHelper.OpenUrl(navigateUri);
            e.Handled = true;
        }

        #endregion
    }
}
