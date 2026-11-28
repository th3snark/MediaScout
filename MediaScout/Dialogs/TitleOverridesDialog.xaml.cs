using System.Windows;
using MediaScout.Helpers;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    // Edits the per-title naming overrides sidecar (see TitleOverridesStore) for one already-matched
    // TV show or movie. Blank = inherit the global format. Saved overrides are bound to the current
    // match ID, so they only apply while the folder stays matched to this same series/movie.
    public partial class TitleOverridesDialog : Window
    {
        public TitleOverridesDialog(string titleName, string folderPath, string matchedId, bool isTv, NamingPreviewSample sample)
        {
            InitializeComponent();

            TitleOverridesViewModel viewModel = new(titleName, folderPath, matchedId, isTv, sample,
                message => Helpers.AppMessageBox.Show(this, message, Helpers.MessageCaptions.Error, MessageBoxButton.OK, MessageBoxImage.Error),
                question => Helpers.AppMessageBox.Show(this, question, Helpers.MessageCaptions.ClearNamingOverrides, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes);
            viewModel.CloseRequested += result => DialogResult = result;
            DataContext = viewModel;
        }
    }
}
