using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The Movies settings; the logic lives in <see cref="ViewModels.Settings.MoviesSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsMoviesPanel : UserControl
    {
        public SettingsMoviesPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
