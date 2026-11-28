using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Errors")]
public class MovieErrorPathTests : MovieTestBase
{
    public MovieErrorPathTests(AppFixture app) : base(app)
    {
    }

    /// <summary>Starts Process on the named movies, watching for a dialog while it works; returns the log and the text of any dialog that appeared (null if none).</summary>
    private (string Log, string? Dialog) ProcessWatching(params string[] names)
    {
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());
        StartCommand("Process", names);
        Thread.Sleep(700); // let the context menu popup finish closing: it is a window of the app too
        string? dialog = null;
        FlaUI.Core.Tools.Retry.WhileFalse(() =>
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

    [UiFact]
    public void ACorruptOverridesFile_IsTreatedAsNoOverrides_AndIsNeverOverwritten()
    {
        ResetLibrary();
        ScriptMovies();
        File.WriteAllText(OverridesFile(TestLibrary.MovieWithOverrides), "{ this is not json");
        Reload();
        Assert.Equal(string.Empty, Badge(TestLibrary.MovieWithOverrides));

        (string log, string? dialog) = ProcessWatching(TestLibrary.MovieWithOverrides);

        Assert.Null(dialog);
        Assert.Contains(": Done", log);
        // The override ("{0}", no year) is unreadable, so the global "{0} ({1})" applies.
        Assert.Equal("{ this is not json", File.ReadAllText(Path.Combine(App.MovieFolder!, "Heat (1995)", "mediascout.overrides.json")));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Heat (1995)", "Heat.mkv")));
    }

    [UiFact]
    public void ACorruptMetadataFile_DoesNotLeaveAModalBoxBlockingABatchRun()
    {
        ResetLibrary();
        ScriptMovies();
        File.WriteAllText(Path.Combine(ShowFolder(TestLibrary.MoviePlain), "movie.nfo"), "<movie><broken");

        (string log, string? dialog) = ProcessWatching(TestLibrary.MoviePlain, TestLibrary.MovieWithOverrides);
        App.Screenshot("corrupt-movie-nfo");

        Assert.Null(dialog);
        Assert.Contains(": Done", log);
        Assert.Equal(4, VideoCount());
        Assert.Equal("<movie><broken", File.ReadAllText(Path.Combine(ShowFolder(TestLibrary.MoviePlain), "movie.nfo"))); // left alone
    }

    [UiFact]
    public void AMissingMovieFolder_LeavesAnEmptyList_NotACrash()
    {
        ResetLibrary();
        try
        {
            Directory.Delete(App.MovieFolder!, recursive: true);
            Reload();

            Assert.False(App.App!.HasExited, "the app must survive a library folder that no longer exists");
            Assert.Null(Row(TestLibrary.MoviePlain));
            Assert.False(AnyDialogOpen());
        }
        finally
        {
            TestLibrary.CreateMovies(App.MovieFolder!);
        }

        Reload();
        Wait(() => Row(TestLibrary.MoviePlain) is not null, "the list to come back when the folder does");
    }

    [UiFact]
    public void AMetadataServiceThatThrows_ReportsTheError_KeepsEveryFile_AndLeavesTheAppUsable()
    {
        ResetLibrary();
        ScriptMovies(change: movies => movies.Remove("9")); // the service has nothing for Brazil, so asking for it throws

        (string log, string? dialog) = ProcessWatching(TestLibrary.MoviePlain, TestLibrary.MovieWithOverrides);

        Assert.Null(dialog);
        Assert.Contains("No scripted movie with ID 9", log);
        Assert.Equal(4, VideoCount());
        WaitForIdle();

        // Usable again: with the data back, a normal Process works.
        ScriptMovies();
        ProcessMovies(TestLibrary.MoviePlain);
        Assert.True(Directory.Exists(Path.Combine(App.MovieFolder!, "Brazil (1985)")));
    }
}
