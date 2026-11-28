using MediaScout.Helpers;
using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

// Remaining clear paths, the dialog's editing behaviour, and re-matching a title to another series.
public class OverridesBatchTests : UiTestBase
{
    public OverridesBatchTests(AppFixture app) : base(app)
    {
    }

    [Trait("Area", "OverrideClear")]
    [UiFact]
    public void ToolsClearAll_Yes_RemovesEveryOverridesFile_AndBothBadgesGo()
    {
        ResetLibrary();

        ToolsMenu("Clear All TV Show Naming Overrides...");
        Press(Dialog(MessageCaptions.ClearNamingOverrides), "Yes");

        Wait(() => !File.Exists(OverridesFile(TestLibrary.WithOverrides)) && !File.Exists(OverridesFile(TestLibrary.Ignored)), "both overrides files to be removed");
        Wait(() => Badge(TestLibrary.WithOverrides).Length == 0 && Badge(TestLibrary.Ignored).Length == 0, "both badges to go");
        Assert.Contains("Cleared naming overrides: 2 TV shows", TranscriptText());
    }

    [Trait("Area", "OverrideClear")]
    [UiFact]
    public void ToolsClearAll_WhenNoTitleHasOverrides_SaysSoAndDoesNothing()
    {
        ResetLibrary();
        File.Delete(OverridesFile(TestLibrary.WithOverrides));
        File.Delete(OverridesFile(TestLibrary.Ignored));
        Reload();

        ToolsMenu("Clear All TV Show Naming Overrides...");
        Window note = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains("None of these tv shows have naming overrides", AllText(note));
        Press(note, "OK");
    }

    [Trait("Area", "OverrideClear")]
    [UiFact]
    public void ClearingASelection_OnlyTouchesTheSelectedTitles()
    {
        ResetLibrary();

        MultiSelectContextMenu("Clear Naming Overrides", TestLibrary.WithOverrides, TestLibrary.Ignored);
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        string text = AllText(ask);
        Assert.Contains("selected TV shows", text);
        Assert.Contains("2 with overrides (1 active, 1 ignored)", text);
        Press(ask, "No");
        Thread.Sleep(150);
        Assert.True(File.Exists(OverridesFile(TestLibrary.WithOverrides)) && File.Exists(OverridesFile(TestLibrary.Ignored)), "No must keep both files");

        MultiSelectContextMenu("Clear Naming Overrides", TestLibrary.WithOverrides, TestLibrary.Ignored);
        Press(Dialog(MessageCaptions.ClearNamingOverrides), "Yes");
        Wait(() => !File.Exists(OverridesFile(TestLibrary.WithOverrides)) && !File.Exists(OverridesFile(TestLibrary.Ignored)), "the selected titles' files to be removed");
        Assert.Contains("Cleared naming overrides: 2 TV shows", TranscriptText());
    }

    [Trait("Area", "OverrideDialog")]
    [UiFact]
    public void TheDialog_WarnsWhenSeasonOrSpecialsFormatsWouldHideFolders_AndTheNoticesClear()
    {
        ResetLibrary();
        ContextMenu(TestLibrary.Plain, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        try
        {
            Assert.Null(ById(dialog, "txtSeasonWarning"));
            Assert.Null(ById(dialog, "txtSpecialWarning"));

            SetText(dialog, "txtSeasonFormat", "{0} ({2})");
            SetText(dialog, "txtSpecialFormat", "Extras");
            Wait(() => ById(dialog, "txtSeasonWarning") is not null && ById(dialog, "txtSpecialWarning") is not null, "both warnings to appear");
            Assert.Contains("will not be listed", TextOf(ById(dialog, "txtSeasonWarning")));
            Assert.Contains("will not be listed", TextOf(ById(dialog, "txtSpecialWarning")));
            App.Screenshot("overrides-warnings");

            SetText(dialog, "txtSeasonFormat", "Season {1}");
            SetText(dialog, "txtSpecialFormat", "Specials");
            Wait(() => ById(dialog, "txtSeasonWarning") is null && ById(dialog, "txtSpecialWarning") is null, "both warnings to go");
            Press(dialog, "Cancel");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [Trait("Area", "OverrideDialog")]
    [UiFact]
    public void TheDialog_PreviewFollowsWhatYouType()
    {
        ResetLibrary();
        ContextMenu(TestLibrary.Plain, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        try
        {
            SetText(dialog, "txtFolderFormat", "{0}");
            Wait(() => TextOf(ById(dialog, "lblFolderPreview")).Contains("Slow Horses"), "the preview to show the title");
            string plain = TextOf(ById(dialog, "lblFolderPreview"));

            SetText(dialog, "txtFolderFormat", "{0} - Show");
            Wait(() => TextOf(ById(dialog, "lblFolderPreview")) != plain, "the preview to change");
            Assert.Contains("Slow Horses - Show", TextOf(ById(dialog, "lblFolderPreview")));
            Press(dialog, "Cancel");
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [Trait("Area", "OverrideDialog")]
    [UiFact]
    public void Save_WritesTheFormatsAndTheMatchedId_AndTheBadgeAppears_ThenClearInTheDialogRemovesThem()
    {
        ResetLibrary();
        Assert.Equal(string.Empty, Badge(TestLibrary.Plain));

        ContextMenu(TestLibrary.Plain, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        SetText(dialog, "txtFolderFormat", "{0} ({1})");
        Press(dialog, "Save");

        Wait(() => File.Exists(OverridesFile(TestLibrary.Plain)), "the overrides file to be written");
        string saved = File.ReadAllText(OverridesFile(TestLibrary.Plain));
        Assert.Contains("\"MatchedId\": \"3\"", saved);
        Assert.Contains("{0} ({1})", saved);
        Wait(() => Badge(TestLibrary.Plain).Contains("has its own naming formats"), "the badge to appear");

        ClearOverridesFromTheDialog(TestLibrary.Plain);
        Wait(() => !File.Exists(OverridesFile(TestLibrary.Plain)), "the overrides file to be removed");
        Wait(() => Badge(TestLibrary.Plain).Length == 0, "the badge to go");
    }

    [Trait("Area", "OverrideBadges")]
    [UiFact]
    public void ReMatchingToAnotherSeries_IgnoresTheOverrides_AndMatchingBackRestoresThem()
    {
        ResetLibrary();
        Assert.Contains("has its own naming formats", Badge(TestLibrary.WithOverrides));

        SetSavedId(TestLibrary.WithOverrides, "99");
        Reload();
        Wait(() => Badge(TestLibrary.WithOverrides).Contains("are ignored"), "the badge to say the overrides are ignored");
        Assert.True(File.Exists(OverridesFile(TestLibrary.WithOverrides)), "ignoring must leave the file untouched");

        SetSavedId(TestLibrary.WithOverrides, "1");
        Reload();
        Wait(() => Badge(TestLibrary.WithOverrides).Contains("has its own naming formats"), "the overrides to apply again");
    }
}
