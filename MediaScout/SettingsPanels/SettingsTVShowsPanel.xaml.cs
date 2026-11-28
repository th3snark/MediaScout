using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The TVShows settings; the logic lives in <see cref="ViewModels.Settings.TVShowsSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsTVShowsPanel : UserControl
    {
        public SettingsTVShowsPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
