using MediaScout.Helpers;
using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using Xunit;

namespace MediaScout.UiTests;

/// <summary>Shared helpers for driving the main window: rows, context menus, the Tools menu and message boxes.</summary>
[Collection(AppCollection.Name)]
public abstract class UiTestBase
{
    protected UiTestBase(AppFixture app)
    {
        App = app;
        if (app.HasExited)
        {
            app.Restart("the app was no longer running when the next test started");
        }

        app.CloseStrayWindows();
    }

    protected AppFixture App { get; }

    protected Window Main => App.MainWindow!;

    protected string ShowFolder(string name) => Path.Combine(Root, name);

    protected string OverridesFile(string name) => Path.Combine(ShowFolder(name), "mediascout.overrides.json");

    // What differs between the TV Shows and Movies tabs; the Movies tests override these.
    protected virtual string PanelId => "tvShowListPanel";

    protected virtual string TabTitle => "TV Shows";

    protected virtual string Root => App.LibraryFolder!;

    protected virtual string ExampleTitle => TestLibrary.Plain;

    /// <summary>Writes the matched ID the title's metadata file holds, as a re-match to another series or movie would.</summary>
    protected virtual void WriteSavedId(string name, string id) =>
        File.WriteAllText(Path.Combine(ShowFolder(name), "tvshow.nfo"),
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><tvshow><id>{id}</id><title>{name}</title></tvshow>");

    /// <summary>
    /// Rewrites both scratch libraries (restoring any override files a test cleared), opens this tab and reloads its list from disk.
    /// When that fails (an earlier test left the shared app stuck, or something else on the desktop got in the way), the app is
    /// restarted once and the reset tried again, so one bad state costs one test rather than the rest of the run.
    /// </summary>
    protected void ResetLibrary()
    {
        Directory.Delete(App.LibraryFolder!, recursive: true);
        Directory.Delete(App.MovieFolder!, recursive: true);
        TestLibrary.Create(App.LibraryFolder!);
        TestLibrary.CreateMovies(App.MovieFolder!);

        try
        {
            ShowFreshList();
        }
        catch (Exception first)
        {
            App.Restart($"{GetType().Name}: the library reset failed ({first.Message.Split('.')[0]})");
            ShowFreshList();
        }
    }

    private void ShowFreshList()
    {
        // The first click on a tab that has never been shown can be swallowed (the window is still taking focus), so retry it.
        for (int attempt = 0; attempt < 3; attempt++)
        {
            Main.FindFirstDescendant(c => c.ByAutomationId("title").And(c.ByControlType(ControlType.Text)).And(c.ByName(TabTitle)))!.Click();
            if (Retry.WhileNull(() => Main.FindFirstDescendant(c => c.ByAutomationId(PanelId)), TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(100)).Result is not null)
            {
                break;
            }
        }

        // Text left in the search box filters the list; keystrokes that reached the app from outside the tests once left "of"
        // there and emptied the TV list for every later test, so each reset starts unfiltered.
        AutomationElement? search = Main.FindFirstDescendant(c => c.ByAutomationId(PanelId))?.FindFirstDescendant(c => c.ByAutomationId("txtSearch"));
        if (search is not null && !string.IsNullOrEmpty(search.AsTextBox().Text))
        {
            search.AsTextBox().Text = string.Empty;
        }

        ReloadList();
        Wait(() => Row(ExampleTitle) is not null, "the list to reload");
        Thread.Sleep(150); // let the freshly built rows settle so their elements are final
    }

    /// <summary>
    /// Opens a title's Naming Overrides dialog and presses Clear Overrides, which asks first: checks the question mentions the
    /// Recycle Bin, and answers Yes. (The unit tests check the question names the title, which may be the matched name here.)
    /// </summary>
    protected void ClearOverridesFromTheDialog(string title)
    {
        ContextMenu(title, "Naming Overrides...");
        Press(Dialog(DialogNames.NamingOverridesTitle), "Clear Overrides");
        Window ask = App.FindWindowByTitle(MessageCaptions.ClearNamingOverrides, TimeSpan.FromSeconds(5))
            ?? throw new InvalidOperationException($"Clear Overrides did not ask first. Screenshot: {App.Screenshot("clear-overrides-no-question")}");
        Assert.Contains("Recycle Bin", AllText(ask));
        Press(ask, "Yes");
    }

    protected void ReloadList()
    {
        // A tab that has not been shown yet builds its panel lazily, so allow a moment for it to appear.
        AutomationElement panel = Retry.WhileNull(() => Main.FindFirstDescendant(c => c.ByAutomationId(PanelId)), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(250)).Result
            ?? throw new InvalidOperationException($"No panel {PanelId}. Screenshot: {App.Screenshot("panel-missing")}");
        string finished = $"Loading {TabTitle}:"; // the app logs "Loading TV Shows: 4" (the count) when a reload is done
        int before = Count(App.LogText(), finished);
        panel.FindFirstDescendant(c => c.ByAutomationId("btnReloadAll"))!.AsButton().Invoke();
        Wait(() => Count(App.LogText(), finished) > before, "the reload to finish", 20);
    }

    protected AutomationElement? Row(string showName)
    {
        // The same text can also appear outside a list (a detail header shows the selected season's name), so take the first
        // match that sits inside a list item. The name is matched inside UI Automation, not by reading every text's name here.
        foreach (AutomationElement text in Main.FindAllDescendants(c => c.ByControlType(ControlType.Text).And(c.ByName(showName))))
        {
            AutomationElement? item = text;
            while (item is not null && item.ControlType != ControlType.ListItem && item.ControlType != ControlType.DataItem) // a tile / list row, or a Details-grid row
            {
                item = item.Parent;
            }

            if (item is not null)
            {
                return item;
            }
        }

        return null;
    }

    protected void SelectRow(string showName)
    {
        AutomationElement row = Row(showName) ?? throw new InvalidOperationException($"No row for {showName}. Screenshot: {App.Screenshot("row-missing")}. Visible text: {string.Join(" | ", TranscriptText().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0))}");
        row.Click();
        WaitUntilSelected(row); // selecting loads the show's metadata (its ID), which the Naming Overrides commands need
    }

    /// <summary>
    /// Waits for the row to report itself selected. The app's selection handler (which loads the title's metadata) runs on the UI
    /// thread before it can answer UI Automation again, so a selected row means the handler is done.
    /// </summary>
    private static void WaitUntilSelected(AutomationElement row)
    {
        if (!row.Patterns.SelectionItem.IsSupported)
        {
            Thread.Sleep(600);
            return;
        }

        Retry.WhileFalse(() => row.Patterns.SelectionItem.Pattern.IsSelected.ValueOrDefault, TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(50));
        Thread.Sleep(100);
    }

    /// <summary>The badge tooltip text of a row: its Text child that has help text (empty when the row has no badge).</summary>
    protected string Badge(string showName) =>
        Row(showName)?.FindAllDescendants(c => c.ByControlType(ControlType.Text))
            .Select(t => t.Properties.HelpText.ValueOrDefault ?? string.Empty).FirstOrDefault(h => h.Length > 0) ?? string.Empty;

    /// <summary>Selects the first row, Ctrl+clicks the rest, then right-clicks the last one and clicks the menu item.</summary>
    protected void MultiSelectContextMenu(string item, params string[] showNames)
    {
        // Clicks each row's title text, not the row's centre: in a Details grid (DataGrid) the centre of a row can fall outside its
        // cells, where a click selects nothing.
        TitleOf(showNames[0]).Click();
        using (FlaUI.Core.Input.Keyboard.Pressing(FlaUI.Core.WindowsAPI.VirtualKeyShort.CONTROL))
        {
            foreach (string name in showNames.Skip(1))
            {
                TitleOf(name).Click();
            }
        }

        foreach (string name in showNames)
        {
            WaitUntilSelected(Row(name)!);
        }

        Mouse.RightClick(TitleOf(showNames[^1]).GetClickablePoint());
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    private AutomationElement TitleOf(string name) =>
        Row(name)?.FindFirstDescendant(c => c.ByControlType(ControlType.Text).And(c.ByName(name))) ?? throw new InvalidOperationException($"No title text for {name}");

    protected void SetSavedId(string name, string id) => WriteSavedId(name, id);

    protected void Reload() => ReloadList();

    protected static AutomationElement? ById(Window window, string automationId) =>
        window.FindFirstDescendant(c => c.ByAutomationId(automationId));

    protected static void SetText(Window window, string automationId, string text) =>
        ById(window, automationId)!.AsTextBox().Text = text;

    protected static string TextOf(AutomationElement? element) =>
        element is null ? string.Empty : string.Join(" ", element.FindAllDescendants(c => c.ByControlType(ControlType.Text)).Select(t => t.Name).Append(element.Name));

    protected void OpenContextMenu(string showName) => RightClickTitle(showName);

    private void RightClickTitle(string showName)
    {
        SelectRow(showName);
        AutomationElement title = Row(showName)!.FindFirstDescendant(c => c.ByControlType(ControlType.Text).And(c.ByName(showName))) ?? throw new InvalidOperationException($"No title text for {showName}");
        Mouse.RightClick(title.GetClickablePoint());
    }

    /// <summary>Selects the row, right-clicks its title and clicks the named context-menu item.</summary>
    protected void ContextMenu(string showName, string item)
    {
        RightClickTitle(showName);
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    protected bool HasContextMenuItem(string showName, string item)
    {
        RightClickTitle(showName);
        Thread.Sleep(600);
        bool present = FindMenuItem(item) is not null;
        Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        return present;
    }

    protected void ToolsMenu(string item)
    {
        ExpandToolsMenu();
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    /// <summary>Clicks an item of the View menu.</summary>
    protected void ViewMenu(string item)
    {
        ExpandMenu("View");
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    /// <summary>Clicks an item of the File menu.</summary>
    protected void FileMenu(string item)
    {
        ExpandMenu("File");
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    /// <summary>Opens the Tools menu, retrying while the menu bar is not yet (or momentarily not) in the UIA tree.</summary>
    protected void ExpandToolsMenu() => ExpandMenu("Tools");

    /// <summary>Clicks an item of the Help menu.</summary>
    protected void HelpMenu(string item)
    {
        ExpandMenu("Help");
        MenuItem(item).Patterns.Invoke.Pattern.Invoke();
    }

    protected void ExpandMenu(string name)
    {
        AutomationElement menu = Retry.WhileNull(() => Main.FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName(name))), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result
            ?? throw new InvalidOperationException($"The {name} menu was not found. Screenshot: {App.Screenshot("menu-bar-missing")}");
        menu.Patterns.ExpandCollapse.Pattern.Expand();
    }

    /// <summary>Starts a context-menu command and watches while it runs: returns the log and the text of any dialog that appeared (null if none).</summary>
    protected (string Log, string? Dialog) RunCommandWatching(string menuItem, params string[] names)
    {
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());
        ClickCommand(menuItem, names);
        Thread.Sleep(700); // let the context menu popup finish closing: it is a window of the app too
        string? dialog = null;
        Retry.WhileFalse(() =>
        {
            if (App.FindWindowByTitle(DialogNames.TitlePrefix, TimeSpan.FromMilliseconds(100)) is { } window)
            {
                dialog = AllText(window);
                return true;
            }

            return FinishedRuns(App.LogText()) > before;
        }, TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(250));
        return (App.LogText()[offset..], dialog);
    }

    protected AutomationElement MenuItem(string name) =>
        Retry.WhileNull(() => FindMenuItem(name), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result
        ?? throw new InvalidOperationException($"Menu item '{name}' did not appear. Screenshot: {App.Screenshot("menu-missing")}");

    private AutomationElement? FindMenuItem(string name)
    {
        AutomationElement desktop = App.Automation.GetDesktop();

        // The usual case, matched inside UI Automation. The slower scan only covers a name that still carries an access-key underscore.
        return desktop.FindFirstDescendant(c => c.ByControlType(ControlType.MenuItem).And(c.ByName(name)))
            ?? desktop.FindAllDescendants(c => c.ByControlType(ControlType.MenuItem))
                .FirstOrDefault(m => (m.Properties.Name.ValueOrDefault ?? string.Empty).Replace("_", string.Empty) == name);
    }

    /// <summary>Waits for a message box or dialog whose title contains <paramref name="title"/>.</summary>
    protected Window Dialog(string title) =>
        App.FindWindowByTitle(title, TimeSpan.FromSeconds(8))
        ?? throw new InvalidOperationException($"No window titled '{title}' appeared. Screenshot: {App.Screenshot("dialog-missing")}");

    /// <summary>Safety net for a test that fails with a modal dialog open: close it so the next test can use the main window.</summary>
    protected static void CloseIfOpen(Window dialog)
    {
        try
        {
            dialog.Close();
        }
        catch
        {
            // Already closed.
        }
    }

    protected static string AllText(Window window) =>
        string.Join("\n", window.FindAllDescendants().Select(e => e.Properties.Name.ValueOrDefault).Where(n => !string.IsNullOrEmpty(n)));

    // Retried: a window can be found (Win32) a moment before UI Automation exposes its buttons, which made the first press of a run
    // intermittently hit nothing.
    protected static void Press(Window window, string button)
    {
        AutomationElement? found = Retry.WhileNull(() => window.FindFirstDescendant(c => c.ByControlType(ControlType.Button).And(c.ByName(button))), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)).Result
            ?? throw new InvalidOperationException($"No '{button}' button in '{window.Title}'");
        found.AsButton().Invoke();
    }

    protected static void Wait(Func<bool> condition, string what, int seconds = 8)
    {
        Assert.True(Retry.WhileFalse(condition, TimeSpan.FromSeconds(seconds), TimeSpan.FromMilliseconds(200)).Success, $"timed out waiting for {what}");
    }


    // ---- Fetch / Process / Strip: run a context-menu command and wait for the app to log that it finished ----

    protected static int FinishedRuns(string text) => Regex.Matches(text, @"(Fetching|Stripping|Processing)[^\r\n]*: Done").Count;

    protected static int Count(string text, string what) => Regex.Matches(text, Regex.Escape(what)).Count;

    /// <summary>Runs a context-menu command (Fetch, Process, Strip) on the named titles and waits for the run to finish; returns what the app logged during it.</summary>
    protected string RunCommand(string menuItem, params string[] names) => RunCommandCore(menuItem, null, names);

    /// <summary>Like <see cref="RunCommand"/> for a command that first asks "are you sure" (Strip): answers the box titled <paramref name="dialogTitle"/> with Yes.</summary>
    protected string RunConfirmedCommand(string menuItem, string dialogTitle, params string[] names) => RunCommandCore(menuItem, dialogTitle, names);

    /// <summary>Starts a command that asks first (Strip), reads the question, and answers No; nothing may have run afterwards.</summary>
    protected string DeclineCommand(string menuItem, string dialogTitle, params string[] names)
    {
        ClickCommand(menuItem, names);
        Window ask = Dialog(dialogTitle);
        string question = AllText(ask);
        Press(ask, "No");
        Wait(() => App.FindWindowByTitle(dialogTitle, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
        return question;
    }

    /// <summary>Starts a command from the context menu without waiting for it to finish (for cancel / pause tests).</summary>
    protected void StartCommand(string menuItem, params string[] names) => ClickCommand(menuItem, names);

    private void ClickCommand(string menuItem, string[] names)
    {
        if (names.Length == 1)
        {
            ContextMenu(names[0], menuItem);
        }
        else
        {
            MultiSelectContextMenu(menuItem, names);
        }
    }

    private string RunCommandCore(string menuItem, string? confirmTitle, string[] names)
    {
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());
        ClickCommand(menuItem, names);
        if (confirmTitle is not null)
        {
            Press(Dialog(confirmTitle), "Yes");
        }

        bool finished = Retry.WhileFalse(() => FinishedRuns(App.LogText()) > before, TimeSpan.FromSeconds(30), TimeSpan.FromMilliseconds(200)).Success;
        string log = App.LogText()[offset..];
        Assert.True(finished, $"timed out waiting for {menuItem} to finish. Screenshot: {App.Screenshot("command-timeout")}. Dialog: {(App.FindWindowByTitle(DialogNames.TitlePrefix, TimeSpan.FromMilliseconds(300)) is { } dialog ? AllText(dialog) : "none")}. Log:{Environment.NewLine}{log}{Environment.NewLine}Transcript:{Environment.NewLine}{TranscriptText()}");
        return log;
    }

    // ---- The cancel bar (Pause / Cancel / Cancel All), in the UI tree only while an operation runs ----

    protected AutomationElement? PauseButton() => Main.FindFirstDescendant(c => c.ByAutomationId("btnPause"));

    /// <summary>The cancel bar (Pause / Cancel / Cancel All) is only in the UI tree while an operation runs.</summary>
    protected void WaitForBusy() => Wait(() => PauseButton() is not null, "the operation to start (cancel bar shown)");

    protected void WaitForIdle(int seconds = 30) => Wait(() => PauseButton() is null, "the operation to end (cancel bar gone)", seconds);

    protected AutomationElement PauseResumeButton() => PauseButton() ?? throw new InvalidOperationException("The cancel bar is not showing");

    /// <summary>"Skip Current Item" (Cancel) or "Cancel All Operations" (Cancel All), found by tooltip.</summary>
    protected AutomationElement CancelBarButton(string tooltip) =>
        Main.FindAllDescendants(c => c.ByControlType(ControlType.Button)).FirstOrDefault(b => b.Properties.HelpText.ValueOrDefault == tooltip)
        ?? throw new InvalidOperationException($"No '{tooltip}' button; the cancel bar is not showing");

    /// <summary>True when the app has a dialog or message box open (any visible window of it other than the main one).</summary>
    protected bool AnyDialogOpen() => App.FindWindowByTitle(DialogNames.TitlePrefix, TimeSpan.FromMilliseconds(300)) is not null;

    // ---- Settings dialog ----

    protected Window OpenSettings(string tab)
    {
        ToolsMenu("Settings...");
        Window dialog = Dialog(DialogNames.SettingsTitle);
        dialog.FindFirstDescendant(c => c.ByControlType(ControlType.TabItem).And(c.ByName(tab)))!.AsTabItem().Select();
        return dialog;
    }

    /// <summary>Opens a Settings tab (waiting until <paramref name="readyId"/> is there and, for a text box, filled in), runs <paramref name="change"/>, closes the dialog.</summary>
    protected void WithSettingsTab(string tab, string readyId, Action<Window> change)
    {
        Window dialog = OpenSettings(tab);
        bool failed = false;
        try
        {
            Wait(() => ById(dialog, readyId) is { } ready && (ready.ControlType != ControlType.Edit || ready.AsTextBox().Text.Length > 0), $"the {tab} settings to load");
            change(dialog);
        }
        catch
        {
            failed = true;
            throw;
        }
        finally
        {
            App.CloseStrayWindows(); // also closes any child dialog a failed step left open
            bool closed = Retry.WhileFalse(() => App.FindWindowByTitle(DialogNames.SettingsTitle, TimeSpan.FromMilliseconds(300)) is null, TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(200)).Success;
            if (!failed)
            {
                // Only when the step itself passed: a failure here must not hide the step's own failure.
                Assert.True(closed, $"timed out waiting for the Settings dialog to close. Screenshot: {App.Screenshot("settings-not-closing")}");
            }
        }
    }

    /// <summary>Fetch writes metadata only when a metadata format is ticked (neither is by default): ticks Kodi metadata for the duration of <paramref name="body"/> and puts it back.</summary>
    protected void WithKodiMetadata(Action body)
    {
        WithSettingsTab("Metadata", "chkSaveXBMCMeta", d => SetChecked(d, "chkSaveXBMCMeta", true));
        try
        {
            body();
        }
        finally
        {
            WithSettingsTab("Metadata", "chkSaveXBMCMeta", d => SetChecked(d, "chkSaveXBMCMeta", false));
        }
    }

    /// <summary>Types into a settings box and leaves it, which is what saves the value.</summary>
    protected static void EnterText(Window dialog, string automationId, string text)
    {
        TextBox box = ById(dialog, automationId)!.AsTextBox();
        box.Focus();
        box.Text = text;
        Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.TAB);
        Thread.Sleep(300);
    }

    protected static string ValueOf(Window dialog, string automationId) => ById(dialog, automationId)!.AsTextBox().Text;

    protected static void SetChecked(Window dialog, string automationId, bool value)
    {
        CheckBox box = ById(dialog, automationId)!.AsCheckBox();
        box.IsChecked = value;
        Wait(() => box.IsChecked == value, $"{automationId} to become {value}");
    }

    protected string TranscriptText() =>
        string.Join("\n", Main.FindAllDescendants(c => c.ByControlType(ControlType.Text)).Select(t => t.Name));

    /// <summary>Large / Small / Details: the gallery view of the Seasons, Episodes and Movie Files panels (one app-wide, saved setting).</summary>
    protected void SetGalleryMode(string mode)
    {
        AutomationElement radio = Retry.WhileNull(() => Main.FindAllDescendants(c => c.ByControlType(ControlType.RadioButton)).FirstOrDefault(r => r.Name == mode), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result
            ?? throw new InvalidOperationException($"No '{mode}' view button. Screenshot: {App.Screenshot("gallery-mode-missing")}");
        radio.AsRadioButton().IsChecked = true;
        Thread.Sleep(600);
    }

    /// <summary>The first text of every row of a Details grid (the name column).</summary>
    protected string[] GridNames(string gridId) =>
        [.. (ById(Main, gridId) ?? throw new InvalidOperationException($"No grid {gridId}"))
            .FindAllDescendants(c => c.ByControlType(ControlType.DataItem))
            .Select(i => i.FindFirstDescendant(c => c.ByControlType(ControlType.Text))?.Name ?? string.Empty)];

    /// <summary>The first text of every row of the named list (its title), e.g. the episodes in "lstEpisodes" or the files in "lstMovieFiles".</summary>
    protected string[] ListNames(string listId) =>
        [.. (ById(Main, listId) ?? throw new InvalidOperationException($"No list {listId}"))
            .FindAllDescendants(c => c.ByControlType(ControlType.ListItem))
            .Select(i => i.FindFirstDescendant(c => c.ByControlType(ControlType.Text))?.Name ?? string.Empty)];
}
