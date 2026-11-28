using MediaScout.Helpers;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using Xunit;

namespace MediaScout.UiTests;

// The Settings dialog through the real exe. Every setting lives in the scratch root (never the user's real settings), and each
// test puts back what it changed because one app is shared by the whole suite.
[Trait("Area", "Settings")]
public class SettingsDialogTests : MovieTestBase
{
    private const string DefaultFolderFormat = "{0} ({1})";

    public SettingsDialogTests(AppFixture app) : base(app)
    {
    }

    private void WithMoviesTab(Action<Window> change) => WithSettingsTab("Movies", "txtMovieFolderRenameFormat", change);

    private void CloseSettings(Window dialog)
    {
        Press(dialog, "Close");
        Wait(() => App.FindWindowByTitle(DialogNames.SettingsTitle, TimeSpan.FromMilliseconds(300)) is null, "the Settings dialog to close");
    }
    [UiFact]
    public void TheDialog_OpensWithEveryTab_AndCloses()
    {
        ResetLibrary();

        ToolsMenu("Settings...");
        Window dialog = Dialog(DialogNames.SettingsTitle);
        try
        {
            string[] tabs = [.. dialog.FindAllDescendants(c => c.ByControlType(ControlType.TabItem)).Select(t => t.Name)];
            foreach (string tab in new[] { "General", "Metadata", "Movies", "TV Shows", "Folder Monitoring", "Service Authentication", "Subtitles", "Cache", "Transcript", "Presets" })
            {
                Assert.Contains(tab, tabs);
            }

            App.Screenshot("settings-dialog");
            CloseSettings(dialog);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    // The dialog must fit the screen (an earlier size ran off the bottom, hiding Close), and the TV Shows tab, the tallest, must
    // show all of its settings without scrolling.
    [UiFact]
    public void TheDialog_FitsTheScreen_CloseIsVisible_AndTheTvShowsTabNeedsNoScrolling()
    {
        ResetLibrary();

        ToolsMenu("Settings...");
        Window dialog = Dialog(DialogNames.SettingsTitle);
        try
        {
            System.Drawing.Rectangle screen = App.Automation.GetDesktop().BoundingRectangle;
            System.Drawing.Rectangle bounds = dialog.BoundingRectangle;
            Assert.True(bounds.Top >= screen.Top && bounds.Bottom <= screen.Bottom, $"the dialog {bounds} runs off the screen {screen}");

            AutomationElement close = dialog.FindFirstDescendant(c => c.ByAutomationId("btnClose"))!;
            Assert.False(close.IsOffscreen, "the Close button is off screen");
            Assert.True(close.BoundingRectangle.Bottom <= screen.Bottom, "the Close button is below the screen's bottom edge");

            dialog.FindFirstDescendant(c => c.ByControlType(ControlType.TabItem).And(c.ByName("TV Shows")))!.AsTabItem().Select();
            AutomationElement last = Retry.WhileNull(() => dialog.FindFirstDescendant(c => c.ByAutomationId("btnSetTVFolders")), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)).Result
                ?? throw new InvalidOperationException("the TV Shows tab never showed Set TV Folders");
            Assert.False(last.IsOffscreen, "Set TV Folders is scrolled out of view on the TV Shows tab");
            Assert.True(last.BoundingRectangle.Bottom <= close.BoundingRectangle.Top, "the TV Shows tab runs underneath the Close button");

            App.Screenshot("settings-dialog-tvshows");
            CloseSettings(dialog);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void EveryTab_ShowsItsControls_WhenSelected()
    {
        ResetLibrary();

        ToolsMenu("Settings...");
        Window dialog = Dialog(DialogNames.SettingsTitle);
        try
        {
            foreach (string tab in new[] { "General", "Metadata", "Movies", "TV Shows", "Folder Monitoring", "Service Authentication", "Subtitles", "Cache", "Transcript", "Presets" })
            {
                dialog.FindFirstDescendant(c => c.ByControlType(ControlType.TabItem).And(c.ByName(tab)))!.AsTabItem().Select();
                Wait(() => dialog.FindAllDescendants(c => c.ByControlType(ControlType.CheckBox).Or(c.ByControlType(ControlType.Edit)).Or(c.ByControlType(ControlType.ComboBox)).Or(c.ByControlType(ControlType.List))).Length > 0, $"the {tab} tab to show controls");
            }

            CloseSettings(dialog);
        }
        finally
        {
            CloseIfOpen(dialog);
        }
    }

    [UiFact]
    public void MovieFolderFormat_PreviewFollowsTyping_SavesOnLeavingTheBox_ReachesTheBackup_AndComesBackWhenReopened()
    {
        ResetLibrary();
        try
        {
            WithMoviesTab(dialog =>
            {
                Assert.Equal(DefaultFolderFormat, ValueOf(dialog, "txtMovieFolderRenameFormat"));
                string before = TextOf(ById(dialog, "lblMovieFolderRenameExample"));

                EnterText(dialog, "txtMovieFolderRenameFormat", "{0} [{1}]");
                Wait(() => TextOf(ById(dialog, "lblMovieFolderRenameExample")) != before, "the example to change");
                Assert.Contains("[", TextOf(ById(dialog, "lblMovieFolderRenameExample")));
                App.Screenshot("settings-movies");
            });

            // Closing the dialog mirrors the settings to the canonical backup (the regression behind issue #6).
            Assert.Equal("{0} [{1}]", App.SavedSetting("MovieFolderNameFormat"));

            WithMoviesTab(dialog => Assert.Equal("{0} [{1}]", ValueOf(dialog, "txtMovieFolderRenameFormat")));
        }
        finally
        {
            WithMoviesTab(dialog => EnterText(dialog, "txtMovieFolderRenameFormat", DefaultFolderFormat));
        }

        Assert.Equal(DefaultFolderFormat, App.SavedSetting("MovieFolderNameFormat"));
    }

    [UiFact]
    public void ANewMovieFolderFormat_IsUsedByTheNextProcess()
    {
        ResetLibrary();
        ScriptMovies();
        try
        {
            WithMoviesTab(dialog => EnterText(dialog, "txtMovieFolderRenameFormat", "{0} - Film"));

            ProcessMovies(TestLibrary.MoviePlain);

            Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Brazil - Film", "Brazil.mkv")), "the new format must apply without a restart: " + string.Join(" | ", Tree()));
        }
        finally
        {
            WithMoviesTab(dialog => EnterText(dialog, "txtMovieFolderRenameFormat", DefaultFolderFormat));
        }
    }

    [UiFact]
    public void TurningRenameFilesOff_IsSaved_AndProcessThenLeavesNamesAlone()
    {
        ResetLibrary();
        ScriptMovies();
        try
        {
            WithMoviesTab(dialog =>
            {
                CheckBox rename = ById(dialog, "chkRenameMovieFiles")!.AsCheckBox();
                Assert.True(rename.IsChecked);
                rename.IsChecked = false;
                Wait(() => rename.IsChecked == false, "the box to clear");
            });

            Assert.Equal("False", App.SavedSetting("RenameMovieFiles"));

            ProcessMovies(TestLibrary.MoviePlain);

            // Metadata is still written, but nothing is renamed.
            Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Brazil", "Brazil.1080p.mkv")), "names must be left alone: " + string.Join(" | ", Tree()));
        }
        finally
        {
            WithMoviesTab(dialog =>
            {
                CheckBox rename = ById(dialog, "chkRenameMovieFiles")!.AsCheckBox();
                rename.IsChecked = true;
                Wait(() => rename.IsChecked == true, "the box to be ticked");
            });
        }

        Assert.Equal("True", App.SavedSetting("RenameMovieFiles"));
    }

    [UiFact]
    public void TheRealSettings_AreUntouchedByAllOfThis()
    {
        Assert.Empty(App.RealDataChanges());
    }
}
