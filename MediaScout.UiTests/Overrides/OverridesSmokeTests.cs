using MediaScout.Helpers;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Xunit;

namespace MediaScout.UiTests;

public class OverridesSmokeTests : UiTestBase
{
    public OverridesSmokeTests(AppFixture app) : base(app)
    {
    }

    [Trait("Area", "OverrideBadges")]
    [UiFact]
    public void TheListBadges_AreRightBeforeAnyTitleIsSelected()
    {
        ResetLibrary();

        Assert.Contains("has its own naming formats", Badge(TestLibrary.WithOverrides));
        Assert.Contains("are ignored", Badge(TestLibrary.Ignored));
        Assert.Equal(string.Empty, Badge(TestLibrary.Plain));
        App.Screenshot("badges");
    }

    [Trait("Area", "OverrideBadges")]
    [UiFact]
    public void TheContextMenu_OffersClear_OnlyForTitlesWithOverrides()
    {
        ResetLibrary();

        Assert.True(HasContextMenuItem(TestLibrary.WithOverrides, "Clear Naming Overrides"));
        Assert.True(HasContextMenuItem(TestLibrary.WithOverrides, "Naming Overrides..."));
        Assert.False(HasContextMenuItem(TestLibrary.Plain, "Clear Naming Overrides"));
        Assert.True(HasContextMenuItem(TestLibrary.Plain, "Naming Overrides..."));
    }

    [Trait("Area", "OverrideDialog")]
    [UiFact]
    public void NamingOverridesDialog_ShowsTheSavedFormats_AndCancelChangesNothing()
    {
        ResetLibrary();
        string before = File.ReadAllText(OverridesFile(TestLibrary.WithOverrides));

        ContextMenu(TestLibrary.WithOverrides, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        string[] values = [.. dialog.FindAllDescendants(c => c.ByControlType(ControlType.Edit)).Select(e => e.Patterns.Value.PatternOrDefault?.Value.ValueOrDefault ?? string.Empty)];
        App.Screenshot("overrides-dialog");
        Assert.Contains("Season {1}", values);

        Press(dialog, "Cancel");
        Wait(() => App.FindWindowByTitle(DialogNames.NamingOverridesTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
        Assert.Equal(before, File.ReadAllText(OverridesFile(TestLibrary.WithOverrides)));
    }

    [Trait("Area", "OverrideDialog")]
    [UiFact]
    public void NamingOverrides_ForATitleNeverFetched_TellsYouToFetchFirst()
    {
        ResetLibrary();

        ContextMenu(TestLibrary.NeverFetched, "Naming Overrides...");
        Window prompt = Dialog(MessageCaptions.MatchRequired);
        Assert.Contains("Fetch or Process this show first", AllText(prompt));
        Press(prompt, "OK");
    }

    [Trait("Area", "OverrideClear")]
    [UiFact]
    public void ClearingOneTitle_AsksFirst_NoKeeps_YesRemovesAndTheBadgeGoes()
    {
        ResetLibrary();

        ContextMenu(TestLibrary.WithOverrides, "Clear Naming Overrides");
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains(TestLibrary.WithOverrides, AllText(ask));
        Press(ask, "No");
        Thread.Sleep(150);
        Assert.True(File.Exists(OverridesFile(TestLibrary.WithOverrides)), "No must keep the file");
        Assert.Contains("has its own naming formats", Badge(TestLibrary.WithOverrides));

        ContextMenu(TestLibrary.WithOverrides, "Clear Naming Overrides");
        Press(Dialog(MessageCaptions.ClearNamingOverrides), "Yes");
        Wait(() => !File.Exists(OverridesFile(TestLibrary.WithOverrides)), "the overrides file to be removed");
        Wait(() => Badge(TestLibrary.WithOverrides).Length == 0, "the badge to go");
        Assert.Contains("Cleared naming overrides: 1 TV show", TranscriptText());
        Assert.True(File.Exists(OverridesFile(TestLibrary.Ignored)), "other titles are untouched");
    }

    [Trait("Area", "OverrideClear")]
    [UiFact]
    public void ToolsClearAll_ShowsTheCounts_AndNoChangesNothing()
    {
        ResetLibrary();

        ToolsMenu("Clear All TV Show Naming Overrides...");
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains("2 with overrides (1 active, 1 ignored)", AllText(ask));
        Press(ask, "No");
        Thread.Sleep(150);

        Assert.True(File.Exists(OverridesFile(TestLibrary.WithOverrides)));
        Assert.True(File.Exists(OverridesFile(TestLibrary.Ignored)));
    }
}
