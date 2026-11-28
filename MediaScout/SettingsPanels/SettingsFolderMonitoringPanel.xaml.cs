using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The Folder Monitoring settings; the logic lives in <see cref="ViewModels.Settings.FolderMonitoringSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsFolderMonitoringPanel : UserControl
    {
        public SettingsFolderMonitoringPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
