using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The General settings; the logic lives in <see cref="ViewModels.Settings.GeneralSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsGeneralPanel : UserControl
    {
        public SettingsGeneralPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
