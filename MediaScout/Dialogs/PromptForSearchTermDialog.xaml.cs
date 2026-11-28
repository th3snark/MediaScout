using MediaScout.ViewModels.Dialogs;
using System.Windows;

namespace MediaScout
{
    public partial class PromptForSearchTermDialog : Window
    {
        private readonly PromptForSearchTermViewModel _viewModel;

        public PromptForSearchTermDialog(string searchObjectName, string? term, string? year, bool forced, bool skip, bool isMovieSearch, string? idOrSlug = null)
        {
            InitializeComponent();

            _viewModel = new PromptForSearchTermViewModel(searchObjectName, term, year, forced, skip, isMovieSearch, idOrSlug);
            _viewModel.CloseRequested += result => DialogResult = result;
            DataContext = _viewModel;
        }

        public DecisionType Decision => _viewModel.Decision;

        public string? Term => _viewModel.ResultTerm;

        public string? Year => _viewModel.ResultYear;

        public string? IdOrSlug => _viewModel.Decision == DecisionType.Continue ? _viewModel.IdOrSlug : null;
    }
}
