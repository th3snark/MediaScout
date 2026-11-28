using System;
using CommunityToolkit.Mvvm.Input;
using MediaScout.Helpers;

namespace MediaScout.ViewModels
{
    /// <summary>The windows the Help menu opens; the main window supplies them, so the view model owns no window.</summary>
    public interface IHelpDialogs
    {
        void ShowAbout();

        void ShowCredits();

        void ShowMetadataServices();

        void ShowUpdates();
    }

    /// <summary>
    /// The Help menu: which dialog or web page each entry opens. Dialogs come from <see cref="IHelpDialogs"/> and web pages
    /// go through the supplied opener, so the commands can be tested without a window or a browser.
    /// </summary>
    public sealed class HelpMenuViewModel
    {
        public const string WhatsNewUrl = "https://mediascout.e2e4.co.uk/whats-new/";

        public const string FeedbackUrl = "https://github.com/th3snark/MediaScout/issues/new/choose";

        public HelpMenuViewModel(IHelpDialogs dialogs, Action<string> openUrl)
        {
            ArgumentNullException.ThrowIfNull(dialogs);
            ArgumentNullException.ThrowIfNull(openUrl);

            AboutCommand = new RelayCommand(dialogs.ShowAbout);
            CreditsCommand = new RelayCommand(dialogs.ShowCredits);
            MetadataServicesCommand = new RelayCommand(dialogs.ShowMetadataServices);
            CheckForUpdatesCommand = new RelayCommand(dialogs.ShowUpdates);
            WhatsNewCommand = new RelayCommand(() => openUrl(WhatsNewUrl));
            FeedbackCommand = new RelayCommand(() => openUrl(FeedbackUrl));
            // Only opens the support page in the browser: no prompt, no effect on any feature, nothing a donor gets.
            SupportCommand = new RelayCommand(() => openUrl(SupportLinks.Url));
        }

        public IRelayCommand AboutCommand { get; }

        public IRelayCommand CreditsCommand { get; }

        public IRelayCommand MetadataServicesCommand { get; }

        public IRelayCommand CheckForUpdatesCommand { get; }

        public IRelayCommand WhatsNewCommand { get; }

        public IRelayCommand FeedbackCommand { get; }

        public IRelayCommand SupportCommand { get; }
    }
}
