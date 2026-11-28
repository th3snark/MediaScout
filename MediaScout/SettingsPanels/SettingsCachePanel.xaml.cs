using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The Cache settings; the logic lives in <see cref="ViewModels.Settings.CacheSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsCachePanel : UserControl
    {
        public SettingsCachePanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
