using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

// Process All through the real exe, with the metadata scripted (no network) and a scratch library on disk.
[Trait("Area", "ProcessAll")]
public class ProcessAllTests : UiTestBase
{
    private const string DoneLine = "Processing All TV Shows: Done";

    public ProcessAllTests(AppFixture app) : base(app)
    {
    }

    private static FakeMetadataScript.TvEntry Show(string name, string firstAired, string episodeTitle) => new()
    {
        SeriesName = name,
        FirstAired = firstAired,
        Episodes = [new() { Season = 1, Episode = 1, Title = episodeTitle, Aired = firstAired }]
    };

    private FakeMetadataScript.TvEntry The_Bridge => Show("The Bridge (2011)", "2011-09-21", "Pilot");

    private void ScriptShows(int delayMs = 0, Action<Dictionary<string, FakeMetadataScript.TvEntry>>? extra = null)
    {
        Dictionary<string, FakeMetadataScript.TvEntry> tv = new()
        {
            ["1"] = The_Bridge,
            ["2"] = Show("Storyville", "2003-01-01", "First"),
            ["3"] = Show("Slow Horses", "2022-04-01", "Failure's Contagious")
        };
        extra?.Invoke(tv);
        App.WriteScript(new FakeMetadataScript { DelayMs = delayMs, Tv = tv });
    }

    private void PressProcessAll() =>
        Main.FindFirstDescendant(c => c.ByAutomationId("tvShowListPanel"))!.FindFirstDescendant(c => c.ByAutomationId("btnProcessAll"))!.AsButton().Invoke();

    private static new int Count(string text, string what) => Regex.Matches(text, Regex.Escape(what)).Count;

    /// <summary>Presses Process All and waits for the run to log that it is done; returns what the app logged during it.</summary>
    private string ProcessAll(int timeoutSeconds = 30)
    {
        int offset = App.LogText().Length;
        int doneBefore = Count(App.LogText(), DoneLine);
        PressProcessAll();
        Wait(() => Count(App.LogText(), DoneLine) > doneBefore, "Process All to finish", timeoutSeconds);
        return App.LogText()[offset..];
    }

    private string[] Tree() =>
        [.. Directory.EnumerateFileSystemEntries(App.LibraryFolder!, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(App.LibraryFolder!, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];

    [UiFact]
    public void ProcessAll_AppliesAnActiveOverride_IgnoresAStaleOne_AndFixesTheDoubledYear()
    {
        ResetLibrary();
        ScriptShows();

        string log = ProcessAll();
        App.Screenshot("process-all");

        // The Bridge: TVDB's own title already ends in the year, so the folder must not repeat it; its season folder uses the
        // override ("Season {1}") rather than the global "{0} - Season {1}".
        Assert.Equal("episode The Bridge", File.ReadAllText(Path.Combine(App.LibraryFolder!, "The Bridge (2011)", "Season 1", "The Bridge (2011) - 1x01 - Pilot.mkv")));
        // Storyville's overrides were saved for another series: the global season format applies and the file is kept.
        Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, "Storyville (2003)", "Storyville - Season 1", "Storyville - 1x01 - First.mkv")));
        Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, "Storyville (2003)", "mediascout.overrides.json")), "ignored overrides must stay on disk");
        Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, "The Bridge (2011)", "mediascout.overrides.json")));
        Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, "Slow Horses (2022)", "Slow Horses - Season 1", "Slow Horses - 1x01 - Failure's Contagious.mkv")));

        // The show that was never matched is skipped, not renamed.
        Assert.True(Directory.Exists(Path.Combine(App.LibraryFolder!, "Never Fetched")));
        Assert.Contains("Skipped \"Never Fetched\"", log);

        // The stale overrides are mentioned once, and only for Storyville.
        Assert.Equal(1, Count(log, "Naming overrides ignored"));
        Assert.Equal(3, Tree().Count(p => p.EndsWith(".mkv", StringComparison.Ordinal)));
    }

    [UiFact]
    public void WhileProcessing_TheClearOverridesCommands_AreDisabled_AndComeBackAfterwards()
    {
        ResetLibrary();
        ScriptShows(delayMs: 1500);
        int doneBefore = Count(App.LogText(), DoneLine);
        PressProcessAll();
        Thread.Sleep(600); // the first show is now being fetched (slowly)

        Assert.False(IsEnabled(() => ToolsMenuItem("Clear All TV Show Naming Overrides...")), "the Tools item must be greyed out while busy");
        Assert.False(IsEnabled(() => ContextMenuItem(TestLibrary.Ignored, "Clear Naming Overrides")), "the context item must be greyed out while busy");

        Wait(() => Count(App.LogText(), DoneLine) > doneBefore, "Process All to finish", 40);
        Thread.Sleep(800);
        Reload();

        Assert.True(IsEnabled(() => ToolsMenuItem("Clear All TV Show Naming Overrides...")), "the Tools item must work again afterwards");
    }

    [UiFact]
    public void ReMatchedTitle_IsProcessedWithTheGlobalFormats_AndItsOverridesStayOnDisk()
    {
        ResetLibrary();
        SetSavedId(TestLibrary.WithOverrides, "99"); // the same folder, now matched to a different series
        Reload();
        ScriptShows(extra: tv => tv["99"] = Show("Bron", "2011-09-21", "Pilot"));

        string log = ProcessAll();

        Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, "Bron (2011)", "Bron - Season 1", "Bron - 1x01 - Pilot.mkv")), "the global season format applies to the re-matched series");
        string sidecar = File.ReadAllText(Path.Combine(App.LibraryFolder!, "Bron (2011)", "mediascout.overrides.json"));
        Assert.Contains("\"MatchedId\":\"1\"", sidecar); // untouched: matching back to series 1 restores it
        Assert.Equal(2, Count(log, "Naming overrides ignored")); // Storyville (stale) and the re-matched title
    }

    // The app protects media itself: a renamed episode that would land on an existing file gets a numbered name instead of
    // replacing it, so the folder merge never reaches its overwrite prompt and a batch run is never interrupted.
    [UiFact]
    public void ARenameOntoAnExistingFile_KeepsBothFiles_WithoutPrompting()
    {
        ResetLibrary();
        ScriptShows();
        // "The Bridge" is about to be renamed to "The Bridge (2011)", which already exists (created after the list loaded, so only
        // the renamed one is processed) and already holds a file of the name the episode will get.
        string existing = Path.Combine(App.LibraryFolder!, "The Bridge (2011)", "Season 1");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "The Bridge (2011) - 1x01 - Pilot.mkv"), "the file already there");

        string log = ProcessAll();

        string[] contents = [.. Directory.GetFiles(App.LibraryFolder!, "*.mkv", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(App.LibraryFolder!, f).StartsWith("The Bridge", StringComparison.Ordinal))
            .Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
        Assert.Equal(["episode The Bridge", "the file already there"], contents);
        Assert.Equal("the file already there", File.ReadAllText(Path.Combine(existing, "The Bridge (2011) - 1x01 - Pilot.mkv")));
        Assert.False(AnyDialogOpen());
        Assert.DoesNotContain("[ERR]", log);
    }

    private AutomationElement ToolsMenuItem(string name)
    {
        ExpandToolsMenu();
        return MenuItem(name);
    }

    private AutomationElement ContextMenuItem(string show, string name)
    {
        OpenContextMenu(show);
        return MenuItem(name);
    }

    /// <summary>Reads IsEnabled of a menu item, then closes the menu.</summary>
    private bool IsEnabled(Func<AutomationElement> find)
    {
        bool enabled = find().Properties.IsEnabled.ValueOrDefault;
        FlaUI.Core.Input.Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        FlaUI.Core.Input.Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        return enabled;
    }
}
