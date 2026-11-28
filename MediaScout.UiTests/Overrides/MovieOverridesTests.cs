using MediaScout.Helpers;
using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

// The Movies tab has its own row template, context menus, Tools item and dialog mode, so it gets its own checks.
[Trait("Area", "Movies")]
public class MovieOverridesTests : UiTestBase
{
    public MovieOverridesTests(AppFixture app) : base(app)
    {
    }

    protected override string PanelId => "movieListPanel";

    protected override string TabTitle => "Movies";

    protected override string Root => App.MovieFolder!;

    protected override string ExampleTitle => TestLibrary.MoviePlain;

    protected override void WriteSavedId(string name, string id) =>
        File.WriteAllText(Path.Combine(ShowFolder(name), "movie.nfo"),
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><movie><id>{id}</id><title>{name}</title></movie>");

    [UiFact]
    public void TheListBadges_AreRightBeforeAnyMovieIsSelected()
    {
        ResetLibrary();

        Assert.Contains("has its own naming formats", Badge(TestLibrary.MovieWithOverrides));
        Assert.Contains("are ignored", Badge(TestLibrary.MovieIgnored));
        Assert.Equal(string.Empty, Badge(TestLibrary.MoviePlain));
        App.Screenshot("movie-badges");
    }

    [UiFact]
    public void TheContextMenu_OffersClear_OnlyForMoviesWithOverrides()
    {
        ResetLibrary();

        Assert.True(HasContextMenuItem(TestLibrary.MovieWithOverrides, "Clear Naming Overrides"));
        Assert.True(HasContextMenuItem(TestLibrary.MovieWithOverrides, "Naming Overrides..."));
        Assert.False(HasContextMenuItem(TestLibrary.MoviePlain, "Clear Naming Overrides"));
        Assert.True(HasContextMenuItem(TestLibrary.MoviePlain, "Naming Overrides..."));
    }

    [UiFact]
    public void TheDialog_ShowsTheSavedFormat_HasNoSeasonRows_AndCancelChangesNothing()
    {
        ResetLibrary();
        string before = File.ReadAllText(OverridesFile(TestLibrary.MovieWithOverrides));

        ContextMenu(TestLibrary.MovieWithOverrides, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        try
        {
            Assert.Equal("{0}", ById(dialog, "txtFolderFormat")!.AsTextBox().Text);
            Assert.Null(ById(dialog, "txtSeasonFormat"));
            Assert.Null(ById(dialog, "txtSpecialFormat"));
            App.Screenshot("movie-overrides-dialog");
            Press(dialog, "Cancel");
        }
        finally
        {
            CloseIfOpen(dialog);
        }

        Wait(() => App.FindWindowByTitle(DialogNames.NamingOverridesTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");
        Assert.Equal(before, File.ReadAllText(OverridesFile(TestLibrary.MovieWithOverrides)));
    }

    [UiFact]
    public void NamingOverrides_ForAMovieNeverFetched_TellsYouToFetchFirst()
    {
        ResetLibrary();

        ContextMenu(TestLibrary.MovieNeverFetched, "Naming Overrides...");
        Window prompt = Dialog(MessageCaptions.MatchRequired);
        Assert.Contains("Fetch or Process this movie first", AllText(prompt));
        Press(prompt, "OK");
    }

    [UiFact]
    public void ClearingOneMovie_AsksFirst_NoKeeps_YesRemovesAndTheBadgeGoes()
    {
        ResetLibrary();

        ContextMenu(TestLibrary.MovieWithOverrides, "Clear Naming Overrides");
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains(TestLibrary.MovieWithOverrides, AllText(ask));
        Press(ask, "No");
        Thread.Sleep(150);
        Assert.True(File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)), "No must keep the file");

        ContextMenu(TestLibrary.MovieWithOverrides, "Clear Naming Overrides");
        Press(Dialog(MessageCaptions.ClearNamingOverrides), "Yes");
        Wait(() => !File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)), "the overrides file to be removed");
        Wait(() => Badge(TestLibrary.MovieWithOverrides).Length == 0, "the badge to go");
        Assert.Contains("Cleared naming overrides: 1 movie", TranscriptText());
        Assert.True(File.Exists(OverridesFile(TestLibrary.MovieIgnored)), "other movies are untouched");
    }

    [UiFact]
    public void ToolsClearAll_ShowsTheCounts_NoKeeps_YesRemovesBoth()
    {
        ResetLibrary();

        ToolsMenu("Clear All Movie Naming Overrides...");
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains("2 with overrides (1 active, 1 ignored)", AllText(ask));
        Press(ask, "No");
        Thread.Sleep(150);
        Assert.True(File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)) && File.Exists(OverridesFile(TestLibrary.MovieIgnored)));

        ToolsMenu("Clear All Movie Naming Overrides...");
        Press(Dialog(MessageCaptions.ClearNamingOverrides), "Yes");
        Wait(() => !File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)) && !File.Exists(OverridesFile(TestLibrary.MovieIgnored)), "both overrides files to be removed");
        Wait(() => Badge(TestLibrary.MovieWithOverrides).Length == 0 && Badge(TestLibrary.MovieIgnored).Length == 0, "both badges to go");
        Assert.Contains("Cleared naming overrides: 2 movies", TranscriptText());
    }

    [UiFact]
    public void ToolsClearAll_WhenNoMovieHasOverrides_SaysSoAndDoesNothing()
    {
        ResetLibrary();
        File.Delete(OverridesFile(TestLibrary.MovieWithOverrides));
        File.Delete(OverridesFile(TestLibrary.MovieIgnored));
        Reload();

        ToolsMenu("Clear All Movie Naming Overrides...");
        Window note = Dialog(MessageCaptions.ClearNamingOverrides);
        Assert.Contains("None of these movies have naming overrides", AllText(note));
        Press(note, "OK");
    }

    [UiFact]
    public void ClearingASelection_OnlyTouchesTheSelectedMovies()
    {
        ResetLibrary();

        MultiSelectContextMenu("Clear Naming Overrides", TestLibrary.MovieWithOverrides, TestLibrary.MovieIgnored);
        Window ask = Dialog(MessageCaptions.ClearNamingOverrides);
        string text = AllText(ask);
        Assert.Contains("selected movies", text);
        Assert.Contains("2 with overrides (1 active, 1 ignored)", text);
        Press(ask, "Yes");
        Wait(() => !File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)) && !File.Exists(OverridesFile(TestLibrary.MovieIgnored)), "the selected movies' files to be removed");
        Assert.Contains("Cleared naming overrides: 2 movies", TranscriptText());
    }

    [UiFact]
    public void Save_WritesTheFormatAndTheMatchedId_AndTheBadgeAppears_ThenClearInTheDialogRemovesThem()
    {
        ResetLibrary();
        Assert.Equal(string.Empty, Badge(TestLibrary.MoviePlain));

        ContextMenu(TestLibrary.MoviePlain, "Naming Overrides...");
        Window dialog = Dialog(DialogNames.NamingOverridesTitle);
        try
        {
            SetText(dialog, "txtFolderFormat", "{0} Film");
            Press(dialog, "Save");
        }
        finally
        {
            CloseIfOpen(dialog);
        }

        Wait(() => File.Exists(OverridesFile(TestLibrary.MoviePlain)), "the overrides file to be written");
        string saved = File.ReadAllText(OverridesFile(TestLibrary.MoviePlain));
        Assert.Contains("\"MatchedId\": \"9\"", saved);
        Assert.Contains("{0} Film", saved);
        Wait(() => Badge(TestLibrary.MoviePlain).Contains("has its own naming formats"), "the badge to appear");

        ClearOverridesFromTheDialog(TestLibrary.MoviePlain);
        Wait(() => !File.Exists(OverridesFile(TestLibrary.MoviePlain)), "the overrides file to be removed");
        Wait(() => Badge(TestLibrary.MoviePlain).Length == 0, "the badge to go");
    }

    [UiFact]
    public void ReMatchingToAnotherMovie_IgnoresTheOverrides_AndMatchingBackRestoresThem()
    {
        ResetLibrary();
        Assert.Contains("has its own naming formats", Badge(TestLibrary.MovieWithOverrides));

        SetSavedId(TestLibrary.MovieWithOverrides, "99");
        Reload();
        Wait(() => Badge(TestLibrary.MovieWithOverrides).Contains("are ignored"), "the badge to say the overrides are ignored");
        Assert.True(File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)), "ignoring must leave the file untouched");

        SetSavedId(TestLibrary.MovieWithOverrides, "7");
        Reload();
        Wait(() => Badge(TestLibrary.MovieWithOverrides).Contains("has its own naming formats"), "the overrides to apply again");
    }
}
