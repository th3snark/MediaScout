using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "DetailsView")]
public class MovieFilesDetailsViewTests : MovieTestBase
{
    public MovieFilesDetailsViewTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void TheMovieFilesGrid_ProcessesOneSelectedFile_AndLeavesTheOtherAlone()
    {
        ResetLibrary();
        ScriptMovies();
        string heat = Path.Combine(App.MovieFolder!, TestLibrary.MovieWithOverrides);
        File.WriteAllText(Path.Combine(heat, "Heat.trailer.mkv"), "the trailer");
        Reload();
        SelectRow(TestLibrary.MovieWithOverrides);
        Row(TestLibrary.MovieWithOverrides)!.FindAllDescendants(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).First(t => t.Name == TestLibrary.MovieWithOverrides).DoubleClick();
        Wait(() => ById(Main, "lstMovieFiles") is not null, "the movie's files to be listed");
        try
        {
            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgMovieFilesDetails") is not null, "the Movie Files grid to appear");
            Assert.Contains("Heat.trailer.mkv", GridNames("dgMovieFilesDetails"));

            string log = RunCommand("Process", "Heat.trailer.mkv");

            Assert.True(File.Exists(Path.Combine(heat, "Heat - Trailer.mkv")), "the trailer was not renamed. Files: " + string.Join(", ", Directory.GetFiles(heat).Select(Path.GetFileName)) + ". Log: " + log);
            Assert.Equal("the trailer", File.ReadAllText(Path.Combine(heat, "Heat - Trailer.mkv")));
            Assert.Equal("movie Heat", File.ReadAllText(Path.Combine(heat, "Heat.1080p.mkv")));
            Assert.DoesNotContain("[ERR]", log);
            Assert.False(AnyDialogOpen());
        }
        finally
        {
            SetGalleryMode("Large");
        }
    }
}
