using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Cancel")]
public class MovieFetchCancelTests : MovieTestBase
{
    private static readonly string[] Movies = [TestLibrary.MovieWithOverrides, TestLibrary.MovieIgnored, TestLibrary.MoviePlain];

    public MovieFetchCancelTests(AppFixture app) : base(app)
    {
    }

    private int FetchedCount() => Movies.Count(m => File.ReadAllText(Path.Combine(ShowFolder(m), "movie.nfo")).Contains("Fetched", StringComparison.Ordinal));

    [UiFact]
    public void CancelAll_StopsAMovieFetch_AndNoFurtherMovieIsFetched()
    {
        ResetLibrary();
        ScriptMovies(delayMs: 1500, change: movies =>
        {
            movies["7"] = new() { Title = "Heat Fetched", Year = "1995", ReleaseDate = "1995-12-15" };
            movies["8"] = new() { Title = "Alien Fetched", Year = "1979", ReleaseDate = "1979-05-25" };
            movies["9"] = new() { Title = "Brazil Fetched", Year = "1985", ReleaseDate = "1985-02-20" };
        });
        WithKodiMetadata(() =>
        {
            int offset = App.LogText().Length;

            StartCommand("Fetch", Movies);
            WaitForBusy();
            Thread.Sleep(600);
            CancelBarButton("Cancel All Operations").Patterns.Invoke.Pattern.Invoke();
            WaitForIdle();
            Thread.Sleep(3000);

            string log = App.LogText()[offset..];
            Assert.Contains("All Operations Aborted", log);
            Assert.True(FetchedCount() <= 1, "no movie after the in-flight one may be fetched");
            Assert.Equal(4, VideoCount());
            Assert.False(AnyDialogOpen());
        });
    }
}
