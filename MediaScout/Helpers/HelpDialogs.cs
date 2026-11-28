using System;
using System.Windows;
using MediaScout.ViewModels;

namespace MediaScout.Helpers
{
    /// <summary>Opens the Help menu's dialogs on top of a window.</summary>
    public sealed class HelpDialogs(Window owner, Func<MetadataServicesDialog> createMetadataServicesDialog) : IHelpDialogs
    {
        public void ShowAbout() => new AboutDialog(false) { Owner = owner }.ShowDialog();

        public void ShowCredits() => new CreditsDialog { Owner = owner }.ShowDialog();

        public void ShowMetadataServices()
        {
            MetadataServicesDialog dlg = createMetadataServicesDialog();
            dlg.Owner = owner;
            dlg.ShowDialog();
        }

        public void ShowUpdates() => new UpdateDialog { Owner = owner }.ShowDialog();
    }
}
