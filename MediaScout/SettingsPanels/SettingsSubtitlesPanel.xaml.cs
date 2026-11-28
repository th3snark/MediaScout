using System.Windows.Controls;
using System.Windows.Media;
using MediaScout.ViewModels.Settings;

namespace MediaScout.SettingsPanels
{
    // Single home for every subtitle-related setting - consolidates AllowedSubtitles (previously mislabeled "Additional Filetypes" on the
    // General tab) alongside the opt-in download feature's own settings, rather than scattering them across more tabs. The OpenSubtitles API
    // key deliberately stays on the Service Authentication tab (grouped with the TMDB/TVDB keys by credential type), with just a
    // cross-reference note above. The logic lives in SubtitlesSettingsViewModel, which is the panel's DataContext.
    public partial class SettingsSubtitlesPanel : UserControl
    {
        public SettingsSubtitlesPanel()
        {
            InitializeComponent();
            SettingsPanelBinding.CommitTextWhenFocusLeaves(this);
            txtSubtitleLanguages.ToolTip = BuildLanguageReferenceToolTip();
        }

        // A ToolTip can't be scrolled (the mouse leaving the field to reach a scrollbar dismisses it before it can be used), so this stays
        // a short, fixed list rather than the full table.
        private static ToolTip BuildLanguageReferenceToolTip() => new()
        {
            Content = new TextBlock
            {
                Text = SubtitlesSettingsViewModel.LanguageReferenceText,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
            },
        };
    }
}
