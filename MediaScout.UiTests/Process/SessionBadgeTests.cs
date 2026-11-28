using Xunit;

namespace MediaScout.UiTests;

// The opt-in session badges after a TV show: nothing while the setting is off, a Processed badge once a show has been
// processed with it on, gone again after View > Clear Session Badges.
[Trait("Area", "SessionBadges")]
public class SessionBadgeTests : TvTestBase
{
    public SessionBadgeTests(AppFixture app) : base(app)
    {
    }

    private void SetShowBadges(bool on) =>
        WithSettingsTab("General", "chkShowSessionBadges", settings => SetChecked(settings, "chkShowSessionBadges", on));

    private string[] BadgeNames() =>
        [.. Main.FindAllDescendants(c => c.ByAutomationId("SessionBadges")).Select(b => b.Name).Where(n => !string.IsNullOrEmpty(n))];

    [UiFact]
    public void ProcessedShow_GetsABadge_OnlyWhileTheSettingIsOn_AndClearRemovesIt()
    {
        ResetLibrary();
        ScriptShows();

        try
        {
            ProcessShows(TestLibrary.Plain);
            Assert.Empty(BadgeNames()); // off by default: nothing was recorded

            SetShowBadges(true);
            ProcessShows("Slow Horses (2022)"); // the first run renamed it
            Wait(() => BadgeNames().Any(n => n.Contains("Processed", StringComparison.Ordinal)), "the Processed badge to show");
            App.Screenshot("session-badges");

            ViewMenu("Clear Session Badges");
            Wait(() => BadgeNames().Length == 0, "the badges to be cleared");
        }
        finally
        {
            SetShowBadges(false);
        }
    }
}
