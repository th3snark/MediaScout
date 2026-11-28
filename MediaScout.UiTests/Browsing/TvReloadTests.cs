using Xunit;

namespace MediaScout.UiTests;

// The lists are read from disk, so what happens to the library behind the app's back must show up on Reload: a folder renamed,
// deleted or added outside MediaScout, metadata rewritten, and a single-title Reload on a title that no longer exists.
[Trait("Area", "Reload")]
public class TvReloadTests : TvTestBase
{
    public TvReloadTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void AFolderRenamedOutsideTheApp_ShowsUnderItsNewName_AfterReloadAll_BadgeIncluded()
    {
        ResetLibrary();
        Assert.Contains("has its own naming formats", Badge(TestLibrary.WithOverrides));

        Directory.Move(ShowFolder(TestLibrary.WithOverrides), ShowFolder("The Bridge Renamed"));
        Reload();
        Wait(() => Row("The Bridge Renamed") is not null, "the renamed folder to be listed");

        Assert.Null(Row(TestLibrary.WithOverrides));
        Wait(() => Badge("The Bridge Renamed").Contains("has its own naming formats"), "the overrides to travel with the folder");
    }

    [UiFact]
    public void AFolderDeletedOutsideTheApp_LeavesTheList_AfterReloadAll()
    {
        ResetLibrary();
        Assert.NotNull(Row(TestLibrary.Ignored));

        Directory.Delete(ShowFolder(TestLibrary.Ignored), recursive: true);
        Reload();

        Wait(() => Row(TestLibrary.Ignored) is null, "the deleted folder to leave the list");
        Assert.NotNull(Row(TestLibrary.Plain));
    }

    [UiFact]
    public void AFolderAddedOutsideTheApp_AppearsAfterReloadAll()
    {
        ResetLibrary();
        Assert.Null(Row("Fresh Show"));

        Directory.CreateDirectory(Path.Combine(ShowFolder("Fresh Show"), "Season 01"));
        File.WriteAllText(Path.Combine(ShowFolder("Fresh Show"), "Season 01", "Fresh.Show.S01E01.mkv"), "episode");
        Reload();

        Wait(() => Row("Fresh Show") is not null, "the new folder to be listed");
        Assert.Equal(string.Empty, Badge("Fresh Show"));
    }

    [UiFact]
    public void ReloadingOneTitle_PicksUpMetadataChangedOutsideTheApp()
    {
        ResetLibrary();
        Assert.Contains("has its own naming formats", Badge(TestLibrary.WithOverrides));

        SetSavedId(TestLibrary.WithOverrides, "99"); // re-matched to another series behind the app's back
        ContextMenu(TestLibrary.WithOverrides, "Reload");

        Wait(() => Badge(TestLibrary.WithOverrides).Contains("are ignored"), "the badge to say the overrides are now ignored");
        Assert.NotNull(Row(TestLibrary.Plain)); // the rest of the list is as it was
    }

    [UiFact]
    public void ReloadingOneTitle_WhoseFolderWasRenamedOutsideTheApp_DoesNotCrashOrAsk()
    {
        ResetLibrary();

        Directory.Move(ShowFolder(TestLibrary.Plain), ShowFolder("Slow Horses Renamed"));
        ContextMenu(TestLibrary.Plain, "Reload"); // the row still points at the old folder

        Thread.Sleep(1500);
        Assert.False(App.App!.HasExited, "the app must survive reloading a title whose folder has moved");
        Assert.False(AnyDialogOpen(), "no error box may block the list");
        Assert.Contains("no longer at", App.LogText()); // the transcript says what happened to the row

        Reload(); // Reload All is what picks the new name up
        Wait(() => Row("Slow Horses Renamed") is not null, "the renamed folder to be listed after Reload All");
    }
}
