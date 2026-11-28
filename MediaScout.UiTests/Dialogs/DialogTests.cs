using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Every dialog reachable without a network opens with its own name (title and automation id from DialogNames) and closes again;
// the Set Folders and Save Preset As dialogs, which change settings, get a real exercise.
[Trait("Area", "Dialogs")]
public class DialogTests : TvTestBase
{
    public DialogTests(AppFixture app) : base(app)
    {
    }

    /// <summary>
    /// The presets the drop-down lists. A WPF combo box exposes neither its text nor its items while closed, and its items live in
    /// a popup window outside the dialog's UIA tree, so open it, read the list items from the desktop, and close it again.
    /// </summary>
    private List<string> PresetNames(ComboBox combo)
    {
        combo.Expand();
        try
        {
            Thread.Sleep(400);
            return [.. App.Automation.GetDesktop().FindAllDescendants(c => c.ByControlType(ControlType.ListItem)).Select(i => i.Name)];
        }
        finally
        {
            combo.Collapse();
        }
    }
    private static string IdOf(Window dialog) => dialog.Properties.AutomationId.ValueOrDefault ?? string.Empty;

    private void CloseAndWait(Window dialog, string title)
    {
        CloseIfOpen(dialog);
        Wait(() => App.FindWindowByTitle(title, TimeSpan.FromMilliseconds(300)) is null, $"{title} to close");
    }

    [UiFact]
    public void TheHelpDialogs_OpenWithTheirOwnNames_AndClose()
    {
        ResetLibrary();

        foreach ((string item, string title, string id) in new[]
        {
            ("About...", DialogNames.AboutTitle, DialogNames.AboutId),
            ("Credits...", DialogNames.CreditsTitle, DialogNames.CreditsId),
            ("Metadata Services...", DialogNames.MetadataServicesTitle, DialogNames.MetadataServicesId),
            ("Check for Updates...", DialogNames.CheckForUpdatesTitle, DialogNames.CheckForUpdatesId),
        })
        {
            HelpMenu(item);
            Window dialog = Dialog(title);
            try
            {
                Assert.Equal(id, IdOf(dialog));
                Assert.Equal(title, dialog.Title);
                App.Screenshot("dialog-" + id);
            }
            finally
            {
                CloseAndWait(dialog, title);
            }
        }

        Window? left = App.FindWindowByTitle(DialogNames.TitlePrefix, TimeSpan.FromMilliseconds(300));
        Assert.True(left is null, "a dialog was left open: " + left?.Title);
    }

    [UiFact]
    public void TheHelpMenu_HasASupportItem()
    {
        ResetLibrary();

        // Present and named plainly. It is not invoked here, because it opens the real browser; the in-process
        // DialogAndPanelUiTests click it with a faked opener and check the address.
        ExpandMenu("Help");
        try
        {
            Assert.NotNull(MenuItem("Support MediaScout..."));
        }
        finally
        {
            FlaUI.Core.Input.Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        }
    }

    [UiFact]
    public void CheckForUpdates_ExplainsItIsUnavailableOutsideAnInstalledCopy()
    {
        ResetLibrary();

        HelpMenu("Check for Updates...");
        Window dialog = Dialog(DialogNames.CheckForUpdatesTitle);
        try
        {
            Wait(() => AllText(dialog).Contains("outside an installed copy"), "the update dialog to say it cannot check here");
        }
        finally
        {
            CloseAndWait(dialog, DialogNames.CheckForUpdatesTitle);
        }
    }

    [UiFact]
    public void SetMovieFolders_ShowsTheFolders_AndDecliningARemovalKeepsThem()
    {
        ResetLibrary();

        WithSettingsTab("Movies", "btnSetMovieFolders", settings =>
        {
            ById(settings, "btnSetMovieFolders")!.AsButton().Invoke();
            Window folders = Dialog(DialogNames.MovieFoldersTitle);
            try
            {
                Assert.Equal(DialogNames.MovieFoldersId, IdOf(folders));
                Assert.Contains(App.MovieFolder!, AllText(folders));

                // Remove asks first; No keeps the folder.
                folders.FindFirstDescendant(c => c.ByControlType(ControlType.ListItem))!.AsListBoxItem().Select();
                Press(folders, "Delete");
                Window ask = Dialog(MessageCaptions.Folders);
                Assert.Contains(App.MovieFolder!, AllText(ask));
                Press(ask, "No");
                Assert.Contains(App.MovieFolder!, AllText(folders));

                Press(folders, "Cancel");
            }
            finally
            {
                CloseAndWait(folders, DialogNames.MovieFoldersTitle);
            }
        });

        Assert.Contains(App.MovieFolder!, App.SavedSetting("MovieFolders") ?? string.Empty);
    }

    [UiFact]
    public void SetTVFolders_HasItsOwnName_AndListsTheTvFolder()
    {
        ResetLibrary();

        WithSettingsTab("TV Shows", "btnSetTVFolders", settings =>
        {
            ById(settings, "btnSetTVFolders")!.AsButton().Invoke();
            Window folders = Dialog(DialogNames.TVFoldersTitle);
            try
            {
                Assert.Equal(DialogNames.TVFoldersId, IdOf(folders));
                Assert.Contains(App.LibraryFolder!, AllText(folders));
                Press(folders, "Cancel");
            }
            finally
            {
                CloseAndWait(folders, DialogNames.TVFoldersTitle);
            }
        });
    }

    [UiFact]
    public void SavePresetAs_SavesANewPreset_RefusesToOverwriteQuietly_AndItCanBeDeleted()
    {
        ResetLibrary();
        const string name = "UiTest Preset";
        string presets = Path.Combine(App.DataRoot, "Presets");
        try
        {
            WithSettingsTab("Presets", "btnSaveAs", settings =>
            {
                ById(settings, "btnSaveAs")!.AsButton().Invoke();
                Window save = Dialog(DialogNames.SavePresetAsTitle);
                Assert.Equal(DialogNames.SavePresetAsId, IdOf(save));
                SetText(save, "txtName", name);
                Press(save, "Save");
                Wait(() => App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Save Preset As dialog to close");

                ComboBox presetList = ById(settings, "cboPresets")!.AsComboBox();
                bool shown = FlaUI.Core.Tools.Retry.WhileFalse(() => PresetNames(presetList).Contains(name), TimeSpan.FromSeconds(8), TimeSpan.FromMilliseconds(200)).Success;
                Assert.True(shown, $"the new preset was not shown. The drop-down lists: [{string.Join(", ", PresetNames(presetList))}]; files: {string.Join(", ", Directory.GetFiles(presets).Select(Path.GetFileName))}; screenshot {App.Screenshot("preset-not-shown")}");
                Assert.Contains(Directory.GetFiles(presets), f => Path.GetFileName(f).Contains("UiTest", StringComparison.OrdinalIgnoreCase));

                // Saving under the same name asks first; No leaves it as it was.
                ById(settings, "btnSaveAs")!.AsButton().Invoke();
                Window again = Dialog(DialogNames.SavePresetAsTitle);
                SetText(again, "txtName", name);
                Press(again, "Save");
                Window overwrite = Dialog(MessageCaptions.Presets);
                Assert.Contains("already exists", AllText(overwrite));
                Press(overwrite, "No");
                Press(again, "Cancel");
                Wait(() => App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Save Preset As dialog to close");

                // Delete asks first, and Yes removes it from the list and from disk.
                Press(settings, "Delete");
                Window confirm = Dialog(MessageCaptions.Presets);
                Assert.Contains(name, AllText(confirm));
                Press(confirm, "Yes");
                Wait(() => !PresetNames(presetList).Contains(name), "the preset to leave the list");
                Assert.DoesNotContain(Directory.GetFiles(presets), f => Path.GetFileName(f).Contains("UiTest", StringComparison.OrdinalIgnoreCase));
            });
        }
        finally
        {
            foreach (string leftover in Directory.GetFiles(presets).Where(f => Path.GetFileName(f).Contains("UiTest", StringComparison.OrdinalIgnoreCase)))
            {
                File.Delete(leftover);
            }
        }
    }
}
