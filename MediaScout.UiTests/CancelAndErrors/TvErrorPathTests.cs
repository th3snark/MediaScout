using MediaScout.Helpers;
using FlaUI.Core.Tools;
using Xunit;

namespace MediaScout.UiTests;

// Things that go wrong on disk or in the metadata service: the app must stay up, keep every file, say what happened, and never
// leave a modal box blocking a batch.
[Trait("Area", "Errors")]
public class TvErrorPathTests : TvTestBase
{
    public TvErrorPathTests(AppFixture app) : base(app)
    {
    }

    /// <summary>Runs Process All, watching for a dialog while it works; returns the log and the text of any dialog that appeared (null if none).</summary>
    private (string Log, string? Dialog) ProcessAllWatching(int seconds = 30)
    {
        int offset = App.LogText().Length;
        PressProcessAll();
        string? dialog = null;
        Retry.WhileFalse(() =>
        {
            if (App.FindWindowByTitle(DialogNames.TitlePrefix, TimeSpan.FromMilliseconds(100)) is { } window)
            {
                dialog = AllText(window);
                return true;
            }

            return Count(App.LogText()[offset..], "Processing All TV Shows: ") > 0;
        }, TimeSpan.FromSeconds(seconds), TimeSpan.FromMilliseconds(250));
        return (App.LogText()[offset..], dialog);
    }

    [UiFact]
    public void ACorruptOverridesFile_IsTreatedAsNoOverrides_AndIsNeverOverwritten()
    {
        ResetLibrary();
        ScriptShows();
        File.WriteAllText(OverridesFile(TestLibrary.WithOverrides), "{ this is not json");
        Reload();
        Assert.Equal(string.Empty, Badge(TestLibrary.WithOverrides));

        (string log, string? dialog) = ProcessAllWatching();

        Assert.Null(dialog);
        Assert.Contains("Processing All TV Shows: Done", log);
        Assert.Equal("{ this is not json", File.ReadAllText(Path.Combine(Root, "The Bridge (2011)", "mediascout.overrides.json")));
        Assert.False(Directory.Exists(Path.Combine(Root, "The Bridge (2011)", "Season 1")), "the (unreadable) override must not apply");
        Assert.Equal(3, VideoCount());
    }

    [UiFact]
    public void ACorruptMetadataFile_DoesNotLeaveAModalBoxBlockingABatchRun()
    {
        ResetLibrary();
        ScriptShows();
        File.WriteAllText(Path.Combine(ShowFolder(TestLibrary.Plain), "tvshow.nfo"), "<tvshow><broken");

        (string log, string? dialog) = ProcessAllWatching();
        App.Screenshot("corrupt-nfo");

        Assert.Null(dialog);
        Assert.Contains("Processing All TV Shows", log);
        Assert.Equal(3, VideoCount());
    }

    [UiFact]
    public void AMissingLibraryFolder_LeavesAnEmptyList_NotACrash()
    {
        ResetLibrary();
        try
        {
            Directory.Delete(App.LibraryFolder!, recursive: true);
            Reload();

            Assert.False(App.App!.HasExited, "the app must survive a library folder that no longer exists");
            Assert.Null(Row(TestLibrary.Plain));
            Assert.False(AnyDialogOpen());
        }
        finally
        {
            TestLibrary.Create(App.LibraryFolder!);
        }

        Reload();
        Wait(() => Row(TestLibrary.Plain) is not null, "the list to come back when the folder does");
    }

    [UiFact]
    public void AMetadataServiceThatThrows_ReportsTheError_KeepsEveryFile_AndLeavesTheAppUsable()
    {
        ResetLibrary();
        ScriptShows(tv => tv.Remove("3")); // the service has nothing for Slow Horses, so asking for it throws
        int offset = App.LogText().Length;

        PressProcessAll();
        Wait(() => Count(App.LogText()[offset..], "No scripted TV show with ID 3") > 0, "the failure to be logged");
        WaitForIdle();

        Assert.False(AnyDialogOpen(), "a service failure must not raise a dialog");
        Assert.Equal(3, VideoCount());

        // Usable again: with the data back, a normal Process works.
        ScriptShows();
        ProcessShows(TestLibrary.Plain);
        Assert.True(Directory.Exists(Path.Combine(Root, "Slow Horses (2022)")));
    }
}
