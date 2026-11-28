using Xunit;

namespace MediaScout.UiTests;

// Cancel, skip and pause while Process All is running. The fake metadata's DelayMs keeps each show "being fetched" long enough
// to press the buttons mid-run.
[Trait("Area", "Cancel")]
public class TvCancelPauseTests : TvTestBase
{
    private const string SkipTooltip = "Skip Current Item";
    private const string CancelAllTooltip = "Cancel All Operations";
    private const string DoneLine = "Processing All TV Shows: Done";

    public TvCancelPauseTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void CancelAll_StopsTheRun_NothingIsRenamedAfterwards_AndTheAppWorksAgain()
    {
        ResetLibrary();
        ScriptShows(delayMs: 1500);
        string[] before = TvTree();
        int offset = App.LogText().Length;

        PressProcessAll();
        WaitForBusy();
        Thread.Sleep(600); // the first matched show is being fetched (slowly)
        CancelBarButton(CancelAllTooltip).Patterns.Invoke.Pattern.Invoke();
        WaitForIdle();
        Thread.Sleep(3000); // longer than a fetch: a stray continuation would carry on by now

        // Cancel is cooperative: the show already being fetched still gets its folder renamed when the fetch returns, but nothing
        // after that step runs and no further show is started.
        string log = App.LogText()[offset..];
        Assert.Contains("All Operations Aborted", log);
        Assert.DoesNotContain(DoneLine, log);
        Assert.True(RenamedShowCount() <= 1, "no show after the in-flight one may be started");
        Assert.Equal(0, ProcessedEpisodeCount());
        Assert.Equal(before.Count(p => p.EndsWith(".mkv", StringComparison.Ordinal)), VideoCount());
        Assert.False(AnyDialogOpen(), "cancelling must not raise a dialog");

        // Not stuck busy: a normal Process works straight afterwards.
        ResetLibrary(); // the in-flight show was renamed, so put the scratch library back first
        ScriptShows();
        ProcessShows(TestLibrary.Plain);
        Assert.True(File.Exists(Path.Combine(Root, "Slow Horses (2022)", "Slow Horses - Season 1", "Slow Horses - 1x01 - Failure's Contagious.mkv")));
    }

    [UiFact]
    public void SkipCurrentItem_SkipsOneShow_AndTheBatchCarriesOn()
    {
        ResetLibrary();
        ScriptShows(delayMs: 1500);
        int offset = App.LogText().Length;

        PressProcessAll();
        WaitForBusy();
        Thread.Sleep(600);
        CancelBarButton(SkipTooltip).Patterns.Invoke.Pattern.Invoke();
        Wait(() => Count(App.LogText()[offset..], DoneLine) > 0, "the batch to finish after the skip", 45);

        string log = App.LogText()[offset..];
        // The skip lands while that show's metadata lookup is still waiting, and the lookup is aborted: the skipped show is left
        // untouched (no rename, no episodes) and the others finish.
        Assert.Contains(DoneLine, log);
        Assert.Equal(2, RenamedShowCount());
        Assert.Equal(2, ProcessedEpisodeCount()); // three matched shows, one skipped before it got going
        Assert.Equal(3, VideoCount());
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void Pause_HoldsTheRunBetweenShows_AndResumeFinishesIt()
    {
        ResetLibrary();
        ScriptShows(delayMs: 1000);
        int offset = App.LogText().Length;

        PressProcessAll();
        WaitForBusy();
        Thread.Sleep(400);
        PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
        Wait(() => TextOf(PauseResumeButton()).Contains("Resume"), "the Pause button to turn into Resume");

        Thread.Sleep(3500); // long enough for the whole run, were it not paused
        Assert.DoesNotContain(DoneLine, App.LogText()[offset..]);
        Assert.True(RenamedShowCount() < 3, "a paused run must not carry on");

        PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
        Wait(() => Count(App.LogText()[offset..], DoneLine) > 0, "the run to finish after Resume", 30);
        Assert.Equal(3, RenamedShowCount());
        Assert.Equal(3, VideoCount());
    }
}
