using Xunit;

namespace MediaScout.UiTests;

// Cancel, skip and pause while a Fetch runs (the Process versions are in CancelAndErrorTests). The fake metadata's DelayMs keeps
// each title "being fetched" long enough to press the buttons. Strip has no such window: it is a few local file deletes, so there is
// nothing to interrupt.
[Trait("Area", "Cancel")]
public class TvFetchCancelTests : TvTestBase
{
    private const string CancelAll = "Cancel All Operations";
    private const string Skip = "Skip Current Item";
    private static readonly string[] Shows = [TestLibrary.WithOverrides, TestLibrary.Ignored, TestLibrary.Plain];

    public TvFetchCancelTests(AppFixture app) : base(app)
    {
    }

    private void ScriptFetchable(int delayMs) =>
        ScriptShows(tv =>
        {
            tv["1"] = Show("The Bridge Fetched", "2011-09-21", "Pilot");
            tv["2"] = Show("Storyville Fetched", "2003-01-01", "First");
            tv["3"] = Show("Slow Horses Fetched", "2022-04-01", "Failure's Contagious");
        }, delayMs);

    private int FetchedCount() => Shows.Count(s => File.ReadAllText(Path.Combine(ShowFolder(s), "tvshow.nfo")).Contains("Fetched", StringComparison.Ordinal));

    [UiFact]
    public void CancelAll_StopsAFetch_AndNoFurtherShowIsFetched()
    {
        ResetLibrary();
        ScriptFetchable(1500);
        WithKodiMetadata(() =>
        {
            int offset = App.LogText().Length;

            StartCommand("Fetch", Shows);
            WaitForBusy();
            Thread.Sleep(600);
            CancelBarButton(CancelAll).Patterns.Invoke.Pattern.Invoke();
            WaitForIdle();
            Thread.Sleep(3000); // longer than a fetch: a stray continuation would carry on by now

            string log = App.LogText()[offset..];
            Assert.Contains("All Operations Aborted", log);
            Assert.DoesNotContain("Fetching Selected TV Shows: Done", log);
            Assert.True(FetchedCount() <= 1, "no show after the in-flight one may be fetched");
            Assert.Equal(3, VideoCount());
            Assert.False(AnyDialogOpen(), "cancelling must not raise a dialog");
        });
    }

    [UiFact]
    public void SkipCurrentItem_DuringAFetch_KeepsTheBatchGoing()
    {
        ResetLibrary();
        ScriptFetchable(1500);
        WithKodiMetadata(() =>
        {
            int offset = App.LogText().Length;

            StartCommand("Fetch", Shows);
            WaitForBusy();
            Thread.Sleep(600);
            CancelBarButton(Skip).Patterns.Invoke.Pattern.Invoke();
            Wait(() => Count(App.LogText()[offset..], "Fetching Selected TV Shows: Done") > 0, "the fetch to finish after the skip", 45);

            Assert.False(AnyDialogOpen());
            Assert.Equal(3, VideoCount());
        });
    }

    [UiFact]
    public void Pause_HoldsAFetchBetweenShows_AndResumeFinishesIt()
    {
        ResetLibrary();
        ScriptFetchable(1000);
        WithKodiMetadata(() =>
        {
            int offset = App.LogText().Length;

            StartCommand("Fetch", Shows);
            WaitForBusy();
            Thread.Sleep(400);
            PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
            Wait(() => TextOf(PauseResumeButton()).Contains("Resume"), "the Pause button to turn into Resume");

            Thread.Sleep(3500); // long enough for the whole fetch, were it not paused
            Assert.DoesNotContain("Fetching Selected TV Shows: Done", App.LogText()[offset..]);
            Assert.True(FetchedCount() < 3, "a paused fetch must not carry on");

            PauseResumeButton().Patterns.Invoke.Pattern.Invoke();
            Wait(() => Count(App.LogText()[offset..], "Fetching Selected TV Shows: Done") > 0, "the fetch to finish after Resume", 30);
            Assert.Equal(3, FetchedCount());
        });
    }
}
