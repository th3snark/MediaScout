using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// What the app does on its way up, which the shared app (already started, with the first-run wizard off) cannot show: the first-run
// wizard, and the tab it opens on. Each test starts its own scratch copy beside the shared app and shuts it down again.
[Trait("Area", "Startup")]
public class StartupTests : UiTestBase
{
    public StartupTests(AppFixture app) : base(app)
    {
    }

    private static readonly TimeSpan Slow = TimeSpan.FromSeconds(60);

    private static Dictionary<string, string> Settings(string firstRun = "False", string startTab = "TVSeries", string startMaximised = "False") =>
        new() { ["FirstRun"] = firstRun, ["StartTab"] = startTab, ["StartMaximised"] = startMaximised };

    private static WindowVisualState VisualState(Window window) => window.Patterns.Window.Pattern.WindowVisualState.Value;

    private static Window MainOf(ExtraApp app) =>
        app.FindWindow(DialogNames.MainTitle, Slow, exact: true) ?? throw new InvalidOperationException("the main window did not appear");

    private static AutomationElement? Find(Window window, string automationId) =>
        window.FindFirstDescendant(c => c.ByAutomationId(automationId));

    [UiFact]
    public void TheStartTabSetting_DecidesWhichListTheAppOpensOn()
    {
        foreach ((string setting, string shown, string notShown) in new[] { ("Movies", "movieListPanel", "tvShowListPanel"), ("TVSeries", "tvShowListPanel", "movieListPanel") })
        {
            using ExtraApp app = ExtraApp.Launch(Settings(startTab: setting));
            Window main = MainOf(app);
            Wait(() => Find(main, shown) is not null, $"the {setting} list to be shown", 30);
            Assert.Null(Find(main, notShown));
        }
    }

    [UiFact]
    public void TheStartMaximisedSetting_AndTheMaximizedSwitch_EachOpenTheWindowMaximised()
    {
        // Neither: the window opens at its normal size.
        using (ExtraApp plain = ExtraApp.Launch(Settings()))
        {
            Window main = MainOf(plain);
            Wait(() => Find(main, "lstItems") is not null, "the list to load", 30);
            Assert.Equal(WindowVisualState.Normal, VisualState(main));
        }

        // The saved setting alone.
        using (ExtraApp bySetting = ExtraApp.Launch(Settings(startMaximised: "True")))
        {
            Window main = MainOf(bySetting);
            Wait(() => VisualState(main) == WindowVisualState.Maximized, "the window to be maximised by the setting", 30);
        }

        // The command-line switch alone, with the setting off: it works for this launch and saves nothing.
        using (ExtraApp bySwitch = ExtraApp.Launch(Settings(), "/Maximized"))
        {
            Window main = MainOf(bySwitch);
            Wait(() => VisualState(main) == WindowVisualState.Maximized, "the window to be maximised by /Maximized", 30);
            Assert.NotEqual("True", bySwitch.SavedSetting("StartMaximised"));
        }
    }

    [UiFact]
    public void TheFirstRunWizard_WalksThroughItsPages_SavesTheChoices_AndHandsOverToTheApp()
    {
        using ExtraApp app = ExtraApp.Launch(Settings(firstRun: "True"));
        Window wizard = app.FindWindow(DialogNames.FirstRunTitle, Slow)!;
        Assert.NotNull(wizard);
        Assert.Null(app.FindWindow(DialogNames.MainTitle, TimeSpan.Zero, exact: true)); // the app itself waits behind the wizard

        // Page 1: folders. Each button opens the same dialog Settings uses, with its own name.
        Wait(() => Find(wizard, "btnSetTVFolders") is not null, "the folders page", 30);
        Assert.Contains("Select Folders", AllText(wizard));
        Find(wizard, "btnSetTVFolders")!.AsButton().Invoke();
        Window tvFolders = app.FindWindow(DialogNames.TVFoldersTitle, TimeSpan.FromSeconds(10))!;
        Assert.NotNull(tvFolders);
        Press(tvFolders, "Cancel");
        Wait(() => app.FindWindow(DialogNames.TVFoldersTitle, TimeSpan.FromMilliseconds(300)) is null, "the TV folders dialog to close");
        Find(wizard, "btnSetMovieFolders")!.AsButton().Invoke();
        Window movieFolders = app.FindWindow(DialogNames.MovieFoldersTitle, TimeSpan.FromSeconds(10))!;
        Assert.NotNull(movieFolders);
        Press(movieFolders, "Cancel");
        Wait(() => app.FindWindow(DialogNames.MovieFoldersTitle, TimeSpan.FromMilliseconds(300)) is null, "the movie folders dialog to close");
        Find(wizard, "NextButton")!.AsButton().Invoke();

        // Page 2: metadata format. Ticking Kodi and going on saves it.
        Wait(() => Find(wizard, "chkSaveXBMCMeta") is not null, "the metadata page");
        Assert.Contains("Select Metadata Format", AllText(wizard));
        Find(wizard, "chkSaveXBMCMeta")!.AsCheckBox().IsChecked = true;
        Find(wizard, "NextButton")!.AsButton().Invoke();

        // Page 3: optional API keys. Finishing without any closes the wizard and the app opens.
        Wait(() => Find(wizard, "FinishButton") is not null, "the API keys page");
        Assert.Contains("API Keys (Optional)", AllText(wizard));
        Find(wizard, "FinishButton")!.AsButton().Invoke();

        Window main = MainOf(app);
        Assert.NotNull(main);
        Assert.Null(app.FindWindow(DialogNames.FirstRunTitle, TimeSpan.Zero));
        Assert.Equal("True", app.SavedSetting("SaveXBMCMeta"));
    }

    [UiFact]
    public void TheFirstRunWizard_FinishingWithAKey_SavesItAndRestartsWithoutAskingAgain()
    {
        using ExtraApp app = ExtraApp.Launch(Settings(firstRun: "True"));
        Window wizard = app.FindWindow(DialogNames.FirstRunTitle, Slow)!;
        Assert.NotNull(wizard);

        Wait(() => Find(wizard, "NextButton") is not null, "the folders page", 30);
        Find(wizard, "NextButton")!.AsButton().Invoke();
        Wait(() => Find(wizard, "NextButton") is not null && Find(wizard, "chkSaveXBMCMeta") is not null, "the metadata page");
        Find(wizard, "NextButton")!.AsButton().Invoke();

        // Page 3: reveal the TMDB box (a masked box takes no typing through UI Automation) and enter a key, then Finish.
        Wait(() => Find(wizard, "FinishButton") is not null, "the API keys page");
        Find(wizard, "chkShowTMDBAuthToken")!.AsCheckBox().IsChecked = true;
        Wait(() => Find(wizard, "secretTMDBAuthToken")?.FindFirstDescendant(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.Edit)) is not null, "the revealed TMDB box");
        Find(wizard, "secretTMDBAuthToken")!.FindFirstDescendant(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.Edit))!.AsTextBox().Text = "ui-test-key";
        Find(wizard, "FinishButton")!.AsButton().Invoke();

        // MediaScout restarts itself so the key takes effect: the first copy goes, a second one opens straight on the app.
        Assert.True(app.FollowRestart(Slow), "MediaScout did not restart after Finish with a key");
        Window main = MainOf(app);
        Assert.NotNull(main);
        Assert.Null(app.FindWindow(DialogNames.FirstRunTitle, TimeSpan.Zero)); // not the wizard again
        Assert.Equal("ui-test-key", app.SavedSetting("TMDBAuthToken"));
        Assert.Equal("False", app.SavedSetting("FirstRun"));
    }

    [UiFact]
    public void FileExit_ClosesTheApp()
    {
        using ExtraApp app = ExtraApp.Launch(Settings());
        Window main = MainOf(app);
        Wait(() => Find(main, "lstItems") is not null, "the list to load", 30); // a menu opened while the window is still loading closes again
        AutomationElement? exit = null;
        Wait(() =>
        {
            main.FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName("File")))?.Patterns.ExpandCollapse.Pattern.Expand();
            exit = main.Automation.GetDesktop().FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName("Exit").Or(c.ByName("E_xit"))));
            return exit is not null;
        }, "the Exit item");
        exit!.Patterns.Invoke.Pattern.Invoke();
        Wait(() => app.HasExited, "the app to exit", 20);
    }
}
