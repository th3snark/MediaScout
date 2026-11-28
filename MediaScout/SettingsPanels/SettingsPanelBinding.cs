using System.Windows;
using System.Windows.Controls;
using MediaScout.ViewModels.Settings;

namespace MediaScout.SettingsPanels
{
    internal static class SettingsPanelBinding
    {
        /// <summary>Saves the panel's text boxes whenever focus leaves one of its controls (the boxes keep what is typed until then).</summary>
        public static void CommitTextWhenFocusLeaves(UserControl panel) =>
            panel.AddHandler(UIElement.LostFocusEvent, new RoutedEventHandler((_, _) => (panel.DataContext as SettingsPanelViewModel)?.CommitPending()));
    }
}
