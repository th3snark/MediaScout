using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// The View menu (status bar, where the Transcript sits) and the list search box. Moving the Transcript re-lays out the window for good
// (docking back to Bottom does not restore the exact original sizes), so the View menu tests run in their own scratch copy of the app
// rather than in the one shared by the whole suite.
[Trait("Area", "Menus")]
public class ViewMenuTests : UiTestBase
{
    public ViewMenuTests(AppFixture app) : base(app)
    {
    }

    // The menu headers carry an access-key underscore ("Dock _Location", "_Transcript"), so the match is against the name with
    // the underscore before any word, and UI Automation does it: reading every menu item's name into C# walks the whole desktop.
    private static AutomationElement? FindItem(Window main, string name)
    {
        string[] words = name.Split(' ');
        List<string> variants = [name];
        for (int i = 0; i < words.Length; i++)
        {
            string[] withKey = [.. words];
            withKey[i] = "_" + words[i];
            variants.Add(string.Join(' ', withKey));
        }

        ConditionFactory by = main.ConditionFactory;
        return main.Automation.GetDesktop().FindFirstDescendant(by.ByControlType(ControlType.MenuItem).And(new OrCondition([.. variants.Select(v => by.ByName(v))])));
    }

    private static AutomationElement Item(Window main, string name)
    {
        AutomationElement? found = null;
        Wait(() => (found = FindItem(main, name)) is not null, $"the menu item {name}");
        return found!;
    }

    private static void OpenView(Window main, params string[] parents)
    {
        Wait(() =>
        {
            main.FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName("View")))?.Patterns.ExpandCollapse.Pattern.Expand();
            return FindItem(main, "Status Bar") is not null;
        }, "the View menu");
        foreach (string parent in parents)
        {
            Item(main, parent).Patterns.ExpandCollapse.Pattern.Expand();
        }
    }

    private static void Choose(Window main, params string[] path)
    {
        OpenView(main, path[..^1]);
        Item(main, path[^1]).Patterns.Invoke.Pattern.Invoke();
        Thread.Sleep(300); // the menu closes itself
    }

    /// <summary>Whether a View menu item is ticked; opens the menu path to look and closes it again.</summary>
    private static bool IsTicked(Window main, string item, params string[] parents)
    {
        OpenView(main, parents);
        bool ticked = Item(main, item).Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On;
        main.Focus();
        for (int i = 0; i < 3; i++)
        {
            FlaUI.Core.Input.Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        }

        return ticked;
    }

    private static Window Start(ExtraApp app)
    {
        Window main = app.FindWindow(DialogNames.MainTitle, TimeSpan.FromSeconds(60), exact: true) ?? throw new InvalidOperationException("the main window did not appear");
        Wait(() => main.FindFirstDescendant(c => c.ByAutomationId("lstItems")) is not null, "the list to load", 30);
        return main;
    }

    private static bool Shown(Window main, string id) => main.FindFirstDescendant(c => c.ByAutomationId(id)) is not null;

    [UiFact]
    public void TheStatusBarItem_HidesAndShowsTheStatusBar()
    {
        using ExtraApp app = ExtraApp.Launch(new Dictionary<string, string>());
        Window main = Start(app);
        Assert.True(Shown(main, "statusBar"));
        Assert.True(IsTicked(main, "Status Bar"));

        Choose(main, "Status Bar");
        Wait(() => !Shown(main, "statusBar"), "the status bar to hide");
        Assert.False(IsTicked(main, "Status Bar"));

        Choose(main, "Status Bar");
        Wait(() => Shown(main, "statusBar"), "the status bar to come back");
        Assert.True(IsTicked(main, "Status Bar"));
    }

    [UiFact]
    public void TheTranscriptDockLocation_IsOneChoiceAmongSeven_AndHiddenRemovesIt_AndBottomRestoresIt()
    {
        using ExtraApp app = ExtraApp.Launch(new Dictionary<string, string>());
        Window main = Start(app);
        Assert.True(Shown(main, "dgTranscript"));
        Assert.True(IsTicked(main, "Bottom", "Transcript", "Dock Location"));

        Choose(main, "Transcript", "Dock Location", "Left");
        Assert.True(IsTicked(main, "Left", "Transcript", "Dock Location"));
        Assert.False(IsTicked(main, "Bottom", "Transcript", "Dock Location"));
        Wait(() => Shown(main, "dgTranscript"), "the transcript to dock on the left");

        Choose(main, "Transcript", "Hidden");
        Wait(() => !Shown(main, "dgTranscript"), "the transcript to hide");
        Assert.True(IsTicked(main, "Hidden", "Transcript"));
        Assert.False(IsTicked(main, "Left", "Transcript", "Dock Location"));

        Choose(main, "Transcript", "Dock Location", "Bottom");
        Wait(() => Shown(main, "dgTranscript"), "the transcript to come back");
        Assert.True(IsTicked(main, "Bottom", "Transcript", "Dock Location"));
        Assert.False(IsTicked(main, "Hidden", "Transcript"));
    }
}
