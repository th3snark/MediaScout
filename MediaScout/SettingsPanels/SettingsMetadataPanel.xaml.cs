using System.Windows.Controls;

namespace MediaScout.SettingsPanels
{
    /// <summary>The Metadata settings; the logic lives in <see cref="ViewModels.Settings.MetadataSettingsViewModel"/>, which is the panel's DataContext.</summary>
    public partial class SettingsMetadataPanel : UserControl
    {
        public SettingsMetadataPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
        }
    }
}
