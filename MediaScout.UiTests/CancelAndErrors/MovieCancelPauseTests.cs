using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Cancel")]
public class MovieCancelPauseTests : MovieTestBase
{
    private const string DoneLine = "Processing Movies: Done";

    public MovieCancelPauseTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void CancelAll_StopsTheMovieRun_AndNoVideoIsRenamedAfterwards()
    {
        ResetLibrary();
        ScriptMovies(delayMs: 1500);
        int offset = App.LogText().Length;

        StartCommand("Process", AllMovies);
        WaitForBusy();
        Thread.Sleep(600);
        CancelBarButton("Cancel All Operations").Patterns.Invoke.Pattern.Invoke();
        WaitForIdle();
        Thread.Sleep(3000); // longer than a fetch: a stray continuation would carry on by now

        // Cooperative cancel: the movie already being fetched may still get its folder renamed, but no video is renamed and no
        // further movie is started.
        string log = App.LogText()[offset..];
        Assert.Contains("All Operations Aborted", log);
        Assert.DoesNotContain(DoneLine, log);
        Assert.True(RenamedMovieFolderCount() <= 1, "no movie after the in-flight one may be started");
        Assert.Equal(0, ProcessedVideoCount());
        Assert.Equal(4, OriginalVideoCount());
        Assert.False(AnyDialogOpen(), "cancelling must not raise a dialog");
    }

    [UiFact]
    public void SkipCurrentItem_SkipsOneMovie_AndTheBatchCarriesOn()
    {
        ResetLibrary();
        ScriptMovies(delayMs: 1500);
        int offset = App.LogText().Length;

        StartCommand("Process", AllMovies);
        WaitForBusy();
        Thread.Sleep(600);
        CancelBarButton("Skip Current Item").Patterns.Invoke.Pattern.Invoke();
        Wait(() => Count(App.LogText()[offset..], DoneLine) > 0, "the batch to finish after the skip", 45);

        Assert.Equal(2, ProcessedVideoCount()); // three matched movies, one skipped part-way
        Assert.Equal(2, OriginalVideoCount()); // the skipped one and the unmatched one
        Assert.Equal(4, VideoCount());
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void Pause_HoldsTheMovieRunBetweenMovies_AndResumeFinishesIt()
    {
        ResetLibrary();
        ScriptMovies(delayMs: 1000);
        int offset = App.LogText().Length;

        StartCommand("Process", AllMovies);
        WaitForBusy();
        Thread.Sleep(400);
        PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
        Wait(() => TextOf(PauseResumeButton()).Contains("Resume"), "the Pause button to turn into Resume");

        Thread.Sleep(3500);
        Assert.DoesNotContain(DoneLine, App.LogText()[offset..]);
        Assert.True(ProcessedVideoCount() < 3, "a paused run must not carry on");

        PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
        Wait(() => Count(App.LogText()[offset..], DoneLine) > 0, "the run to finish after Resume", 30);
        Assert.Equal(3, ProcessedVideoCount());
        Assert.Equal(4, VideoCount());
    }
}
