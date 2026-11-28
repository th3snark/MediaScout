using System.Windows;
using System.Windows.Automation;
using MediaScout.Models.XML;
using MediaScout.ViewModels.Dialogs;

namespace MediaScout
{
    /// <summary>
    /// Interaction logic for TitleSelectionDialog.xaml
    /// </summary>
    public partial class TitleSelectionDialog : Window
    {
        private readonly TitleSelectionViewModel _viewModel;

        public TitleSelectionDialog(MovieXML movieXML) : this(new TitleSelectionViewModel(movieXML))
        {
        }

        public TitleSelectionDialog(TVShowXML tvShowXML) : this(new TitleSelectionViewModel(tvShowXML))
        {
            Title = Helpers.DialogNames.SelectTVShowTitleTitle;
            AutomationProperties.SetAutomationId(this, Helpers.DialogNames.SelectTVShowTitleId);
            cboTitles.ToolTip = "Choose which title variant to use for this TV show";
        }

        private TitleSelectionDialog(TitleSelectionViewModel viewModel)
        {
            InitializeComponent();

            _viewModel = viewModel;
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
        }

        public string? SelectedTitle => _viewModel.SelectedTitle;
    }
}
