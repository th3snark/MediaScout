using System.Text.Json;
using FlaUI.Core.Tools;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Loading a preset overwrites a set of behaviour settings in one go. These write small preset files of their own (naming a few
// settings each, so every other setting is left alone) and check what Load changes, what it leaves, that the open Settings
// dialog follows, that the next Process obeys it, and that Restore Built-in Presets puts the stock files back. Every test puts
// the settings back through a preset of its own, because one app is shared by the whole suite.
[Trait("Area", "Presets")]
public class PresetBehaviourTests : TvTestBase
{
    // What the scratch user.config starts with (or the factory default where it sets nothing).
    private const string OriginalSeasonFormat = "{0} - Season {1}";
    private const string OriginalFolderFormat = "{0} ({1})";

    public PresetBehaviourTests(AppFixture app) : base(app)
    {
    }

    private string Presets => Path.Combine(App.DataRoot, "Presets");

    private void WritePreset(string fileName, string name, Dictionary<string, object> settings)
    {
        Directory.CreateDirectory(Presets);
        File.WriteAllText(Path.Combine(Presets, fileName), JsonSerializer.Serialize(
            new { name, description = "written by a UI test", mediaScoutVersion = "", settings },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    private void DeleteTestPresets()
    {
        foreach (string file in Directory.GetFiles(Presets, "UiTest*"))
        {
            File.Delete(file);
        }
    }

    /// <summary>Picks a preset in the drop-down (its items live in a popup, outside the dialog's UIA tree).</summary>
    private void SelectPreset(Window settings, string name)
    {
        ComboBox combo = ById(settings, "cboPresets")!.AsComboBox();
        combo.Expand();
        Thread.Sleep(400);
        AutomationElement item = Retry.WhileNull(() => App.Automation.GetDesktop().FindFirstDescendant(c => c.ByControlType(ControlType.ListItem).And(c.ByName(name))), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)).Result
            ?? throw new InvalidOperationException($"Preset '{name}' is not in the drop-down. Screenshot: {App.Screenshot("preset-missing")}");
        item.Click(); // the popup's items do not offer the selection pattern
        Thread.Sleep(500);
    }

    /// <summary>
    /// Presses Open and answers what it asks; returns the question's text (empty when it asked nothing). What is asked depends on the
    /// state: nothing while the settings still match the current preset, a Yes/No warning while they are not saved as a preset, and
    /// "save first?" (Yes = save, No = discard, Cancel) once they were changed since. <paramref name="answer"/> is "Yes" to go ahead
    /// without saving and "No" to back out, whichever question it is.
    /// </summary>
    private string LoadSelectedPreset(Window settings, string answer)
    {
        Press(settings, "Open");
        return AnswerPresetQuestion(answer);
    }

    private string AnswerPresetQuestion(string answer)
    {
        Window? ask = App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromSeconds(2));
        if (ask is null)
        {
            Thread.Sleep(500);
            return string.Empty;
        }

        string question = AllText(ask);
        Press(ask, question.Contains("Save them to", StringComparison.Ordinal) ? (answer == "Yes" ? "No" : "Cancel") : answer);
        Wait(() => App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
        Thread.Sleep(500);
        return question;
    }

    private void SelectSettingsTab(Window settings, string tab) =>
        settings.FindFirstDescendant(c => c.ByControlType(ControlType.TabItem).And(c.ByName(tab)))!.AsTabItem().Select();

    /// <summary>Loads a preset that puts the settings these tests touch back to their starting values.</summary>
    private void RestoreOriginalSettings()
    {
        WritePreset("UiTest_Restore.json", "UiTest Restore", new()
        {
            ["SeasonNameFormat"] = OriginalSeasonFormat,
            ["TVFolderNameFormat"] = OriginalFolderFormat,
            ["SaveXBMCMeta"] = false,
            ["OverWriteFiles"] = false
        });
        WithSettingsTab("Presets", "cboPresets", settings =>
        {
            SelectPreset(settings, "UiTest Restore");
            LoadSelectedPreset(settings, "Yes");
        });
        DeleteTestPresets();
    }

    [UiFact]
    public void LoadingAPreset_AsksFirst_ChangesOnlyItsSettings_AndTheOpenDialogFollows()
    {
        ResetLibrary();
        WritePreset("UiTest_A.json", "UiTest A", new() { ["SeasonNameFormat"] = "S{1}", ["SaveXBMCMeta"] = true });
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                // Change a setting first, so there is something to lose and Open has to ask whichever preset was in force.
                SelectSettingsTab(settings, "TV Shows");
                Wait(() => ById(settings, "txtSeasonNameFormat") is not null, "the TV Shows tab");
                EnterText(settings, "txtSeasonNameFormat", "Z{1}");
                SelectSettingsTab(settings, "Presets");
                Wait(() => ById(settings, "cboPresets") is not null, "the Presets tab");
                SelectPreset(settings, "UiTest A");

                string question = LoadSelectedPreset(settings, "No");
                Assert.Contains("UiTest A", question);
                Assert.NotEqual("S{1}", App.SavedSetting("SeasonNameFormat")); // backing out applies nothing from the preset
                Assert.NotEqual("True", App.SavedSetting("SaveXBMCMeta"));

                LoadSelectedPreset(settings, "Yes");

                Assert.Equal("S{1}", App.SavedSetting("SeasonNameFormat"));
                Assert.Equal("True", App.SavedSetting("SaveXBMCMeta"));
                Assert.Equal(OriginalFolderFormat, App.SavedSetting("TVFolderNameFormat")); // not in the preset: untouched

                // The dialog that is already open shows the new values without being reopened.
                SelectSettingsTab(settings, "TV Shows");
                Wait(() => ValueOf(settings, "txtSeasonNameFormat") == "S{1}", "the TV Shows tab to show the loaded value");
                Assert.Equal(OriginalFolderFormat, ValueOf(settings, "txtTVFolderRenameFormat"));
            });
        }
        finally
        {
            RestoreOriginalSettings();
        }

        Assert.Equal(OriginalSeasonFormat, App.SavedSetting("SeasonNameFormat"));
        Assert.Equal("False", App.SavedSetting("SaveXBMCMeta"));
    }

    [UiFact]
    public void ALoadedPreset_IsObeyedByTheNextProcess()
    {
        ResetLibrary();
        ScriptShows();
        WritePreset("UiTest_B.json", "UiTest B", new() { ["TVFolderNameFormat"] = "{0} - Show", ["SeasonNameFormat"] = "S{1}", ["SaveXBMCMeta"] = true });
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                SelectPreset(settings, "UiTest B");
                LoadSelectedPreset(settings, "Yes");
            });

            string log = ProcessShows(TestLibrary.Plain);

            string folder = Path.Combine(Root, "Slow Horses - Show");
            Assert.True(Directory.Exists(folder), "the preset's folder format must apply without a restart: " + string.Join(" | ", TvTree()));
            Assert.True(File.Exists(Path.Combine(folder, "S1", "Slow Horses - 1x01 - Failure's Contagious.mkv")), "the preset's season format must apply");
            Assert.True(File.Exists(Path.Combine(folder, "tvshow.nfo")), "the preset turned Kodi metadata on");
            Assert.DoesNotContain("[ERR]", log);
        }
        finally
        {
            RestoreOriginalSettings();
        }
    }

    [UiFact]
    public void ASavedPreset_RestoresTheSettingsItCaptured_AfterTheyAreChanged()
    {
        ResetLibrary();
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                ById(settings, "btnSaveAs")!.AsButton().Invoke();
                Window save = Dialog(DialogNames.SavePresetAsTitle);
                SetText(save, "txtName", "UiTest Original");
                Press(save, "Save");
                Wait(() => App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Save Preset As dialog to close");

                SelectSettingsTab(settings, "TV Shows");
                Wait(() => ById(settings, "txtSeasonNameFormat") is not null, "the TV Shows tab");
                EnterText(settings, "txtSeasonNameFormat", "X{1}");
                EnterText(settings, "txtTVFolderRenameFormat", "{0} !");

                SelectSettingsTab(settings, "Presets");
                Wait(() => ById(settings, "cboPresets") is not null, "the Presets tab");
                SelectPreset(settings, "UiTest Original");
                LoadSelectedPreset(settings, "Yes");

                Assert.Equal(OriginalSeasonFormat, App.SavedSetting("SeasonNameFormat"));
                Assert.Equal(OriginalFolderFormat, App.SavedSetting("TVFolderNameFormat"));
            });
        }
        finally
        {
            DeleteTestPresets();
            RestoreOriginalSettings();
        }
    }

    [UiFact]
    public void Save_NamesThePresetItReplaces_ThenUpdatesTheCurrentPreset_AndTheHeaderFollows()
    {
        ResetLibrary();
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                ById(settings, "btnSaveAs")!.AsButton().Invoke();
                Window save = Dialog(DialogNames.SavePresetAsTitle);
                SetText(save, "txtName", "UiTest Tweak");
                Press(save, "Save");
                Wait(() => App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Save Preset As dialog to close");
                Wait(() => ById(settings, "lblActivePreset")?.Name == "UiTest Tweak", "the header to name the preset just saved");

                // Tweak a setting: the header says so, and Save then names the preset before it replaces it.
                SelectSettingsTab(settings, "TV Shows");
                Wait(() => ById(settings, "txtSeasonNameFormat") is not null, "the TV Shows tab");
                EnterText(settings, "txtSeasonNameFormat", "X{1}");

                SelectSettingsTab(settings, "Presets");
                Wait(() => ById(settings, "cboPresets") is not null, "the Presets tab");
                Wait(() => ById(settings, "lblActivePreset")?.Name == "UiTest Tweak (modified)", "the header to say the preset was modified");
                ById(settings, "btnSave")!.AsButton().Invoke();
                Window confirm = Dialog(MessageCaptions.Presets);
                Assert.Contains("UiTest Tweak", AllText(confirm));
                Assert.Contains("SeasonNameFormat", AllText(confirm));
                Press(confirm, "Yes");
                Wait(() => App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
                Assert.Null(App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300))); // a custom preset is not asked for a name again
                Wait(() => ById(settings, "lblActivePreset")?.Name == "UiTest Tweak", "the header to drop (modified) once saved");

                // Change it back, then load the preset: it must bring the tweak back.
                SelectSettingsTab(settings, "TV Shows");
                Wait(() => ById(settings, "txtSeasonNameFormat") is not null, "the TV Shows tab");
                EnterText(settings, "txtSeasonNameFormat", OriginalSeasonFormat);

                SelectSettingsTab(settings, "Presets");
                Wait(() => ById(settings, "cboPresets") is not null, "the Presets tab");
                SelectPreset(settings, "UiTest Tweak");
                LoadSelectedPreset(settings, "Yes");
                Assert.Equal("X{1}", App.SavedSetting("SeasonNameFormat"));
            });
        }
        finally
        {
            DeleteTestPresets();
            RestoreOriginalSettings();
        }
    }

    [UiFact]
    public void TheFileMenu_OpensSavesAndSavesAsPresets_LikeThePresetsTab()
    {
        ResetLibrary();
        WritePreset("UiTest_F.json", "UiTest F", new() { ["SeasonNameFormat"] = "F{1}" });
        try
        {
            // File > Open... picks a preset, asks if there is anything to lose, and applies it.
            FileMenu("Open...");
            Window chooser = Dialog(DialogNames.OpenPresetTitle);
            Assert.Equal(DialogNames.OpenPresetId, chooser.Properties.AutomationId.ValueOrDefault);
            SelectPreset(chooser, "UiTest F");
            Press(chooser, "Open");
            AnswerPresetQuestion("Yes");
            Wait(() => App.SavedSetting("SeasonNameFormat") == "F{1}", "the opened preset to apply");
            Wait(() => Main.Title == "MediaScout [UiTest F]", "the window title to name the opened preset");

            // Change a setting: the title marks it modified. File > Save then names the preset and asks before putting it back.
            WithSettingsTab("TV Shows", "txtSeasonNameFormat", settings => EnterText(settings, "txtSeasonNameFormat", "G{1}"));
            Wait(() => Main.Title == "MediaScout [UiTest F *]", "the window title to mark the preset modified");
            FileMenu("Save");
            Window confirm = Dialog(MessageCaptions.Presets);
            Assert.Contains("UiTest F", AllText(confirm));
            Press(confirm, "Yes");
            Wait(() => File.ReadAllText(Path.Combine(Presets, "UiTest_F.json")).Contains("G{1}"), "File > Save to write the preset");
            Wait(() => Main.Title == "MediaScout [UiTest F]", "the window title to drop the * once saved");
            Assert.False(AnyDialogOpen(), "nothing more is asked once the save is confirmed");

            // File > Save As... starts with the current preset's name and description.
            FileMenu("Save As...");
            Window save = Dialog(DialogNames.SavePresetAsTitle);
            Assert.Equal("UiTest F", ById(save, "txtName")!.AsTextBox().Text);
            Assert.Equal("written by a UI test", ById(save, "txtDescription")!.AsTextBox().Text);
            Press(save, "Cancel");
            Wait(() => App.FindWindowByTitle(DialogNames.SavePresetAsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Save Preset As dialog to close");
        }
        finally
        {
            App.CloseStrayWindows();
            DeleteTestPresets();
            RestoreOriginalSettings();
        }
    }

    [UiFact]
    public void RestoreBuiltInPresets_AsksFirst_AndPutsTheStockFilesBack()
    {
        ResetLibrary();
        string stock = Path.Combine(Presets, "05_Full_Automation.json");
        string original = File.ReadAllText(stock);
        File.WriteAllText(stock, original.Replace("Maximum automation", "EDITED BY A TEST"));
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                Assert.False(ById(settings, "btnDelete")!.IsEnabled, "the Default preset cannot be deleted");

                Press(settings, "Restore Built-in Presets");
                Window ask = Dialog(MessageCaptions.Presets);
                Assert.Contains("Full Automation", AllText(ask));
                Press(ask, "No");
                Wait(() => App.FindWindowByTitle(MessageCaptions.Presets, TimeSpan.FromMilliseconds(300)) is null, "the question to close");
                Assert.Contains("EDITED BY A TEST", File.ReadAllText(stock)); // No leaves the edit alone

                Press(settings, "Restore Built-in Presets");
                Press(Dialog(MessageCaptions.Presets), "Yes");
                Wait(() => !File.ReadAllText(stock).Contains("EDITED BY A TEST", StringComparison.Ordinal), "the stock preset file to be rewritten");
            });

            foreach (string file in new[] { "01_Default.json", "02_Organize_+_Artwork.json", "05_Full_Automation.json" })
            {
                Assert.True(File.Exists(Path.Combine(Presets, file)), $"{file} should exist");
            }
        }
        finally
        {
            File.WriteAllText(stock, original);
        }
    }

    [UiFact]
    public void ACorruptPresetFile_IsSkipped_AndTheOthersStillList()
    {
        ResetLibrary();
        File.WriteAllText(Path.Combine(Presets, "UiTest_Corrupt.json"), "{ this is not a preset");
        WritePreset("UiTest_Fine.json", "UiTest Fine", new() { ["OverWriteFiles"] = false });
        try
        {
            WithSettingsTab("Presets", "cboPresets", settings =>
            {
                SelectPreset(settings, "UiTest Fine"); // the corrupt file neither blanked the drop-down nor raised an error box (the Settings dialog is still the only window)
                Assert.Null(App.FindWindowByTitle(MessageCaptions.Error, TimeSpan.FromMilliseconds(300)));
            });
        }
        finally
        {
            DeleteTestPresets();
        }
    }
}
