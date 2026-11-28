using System.Collections.Generic;
using MediaScout.ViewModels;
using Xunit;

namespace MediaScout.Tests
{
    public class HelpMenuViewModelTests
    {
        private sealed class RecordingDialogs : IHelpDialogs
        {
            public List<string> Shown { get; } = [];

            public void ShowAbout() => Shown.Add("About");

            public void ShowCredits() => Shown.Add("Credits");

            public void ShowMetadataServices() => Shown.Add("MetadataServices");

            public void ShowUpdates() => Shown.Add("Updates");
        }

        [Fact]
        public void DialogCommandsOpenTheirDialog()
        {
            RecordingDialogs dialogs = new();
            HelpMenuViewModel sut = new(dialogs, _ => { });

            sut.AboutCommand.Execute(null);
            sut.CreditsCommand.Execute(null);
            sut.MetadataServicesCommand.Execute(null);
            sut.CheckForUpdatesCommand.Execute(null);

            Assert.Equal(["About", "Credits", "MetadataServices", "Updates"], dialogs.Shown);
        }

        [Fact]
        public void FeedbackOpensTheMainRepositorysIssueChooser()
        {
            Assert.Equal("https://github.com/th3snark/MediaScout/issues/new/choose", HelpMenuViewModel.FeedbackUrl);
        }

        [Fact]
        public void WebCommandsOpenTheirPageAndNoDialog()
        {
            RecordingDialogs dialogs = new();
            List<string> opened = [];
            HelpMenuViewModel sut = new(dialogs, opened.Add);

            sut.WhatsNewCommand.Execute(null);
            sut.FeedbackCommand.Execute(null);
            sut.SupportCommand.Execute(null);

            Assert.Equal([HelpMenuViewModel.WhatsNewUrl, HelpMenuViewModel.FeedbackUrl, MediaScout.Helpers.SupportLinks.Url], opened);
            Assert.Empty(dialogs.Shown);
        }
    }
}
