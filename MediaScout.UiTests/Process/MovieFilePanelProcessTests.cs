using FlaUI.Core.Definitions;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "PanelProcess")]
public class MovieFilePanelProcessTests : MovieTestBase
{
    public MovieFilePanelProcessTests(AppFixture app) : base(app)
    {
    }

    /// <summary>Double-click a movie to see its files.</summary>
    private void OpenFiles(string movie)
    {
        SelectRow(movie);
        Row(movie)!.FindAllDescendants(c => c.ByControlType(ControlType.Text)).First(t => t.Name == movie).DoubleClick(); // the handler is on the tile's content, not the row
        Wait(() => ById(Main, "lstMovieFiles") is not null, $"the files of {movie} to be listed");
    }

    [UiFact]
    public void ProcessingOneMovieFile_LeavesTheMoviesOtherFilesAlone()
    {
        ResetLibrary();
        ScriptMovies();
        string heat = Path.Combine(App.MovieFolder!, TestLibrary.MovieWithOverrides);
        File.WriteAllText(Path.Combine(heat, "Heat.trailer.mkv"), "the trailer");
        Reload();
        OpenFiles(TestLibrary.MovieWithOverrides);

        string log = RunCommand("Process", "Heat.trailer.mkv");

        Assert.Equal("the trailer", File.ReadAllText(Path.Combine(heat, "Heat - Trailer.mkv"))); // a trailer is named as one
        Assert.Equal("movie Heat", File.ReadAllText(Path.Combine(heat, "Heat.1080p.mkv"))); // the main file is untouched
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void ProcessingOneLooseMovieFile_LeavesTheOtherLooseFileAlone()
    {
        ResetLibrary();
        App.WriteScript(new FakeMetadataScript
        {
            Movies = new Dictionary<string, FakeMetadataScript.MovieEntry>
            {
                ["10"] = new() { Title = "Casablanca", Year = "1942", ReleaseDate = "1942-11-26" },
                ["11"] = new() { Title = "Vertigo", Year = "1958", ReleaseDate = "1958-05-09" }
            },
            FileMatches = new Dictionary<string, string> { ["Casablanca"] = "10", ["Vertigo"] = "11" }
        });
        File.WriteAllText(Path.Combine(App.MovieFolder!, "Casablanca.1942.mkv"), "loose casablanca");
        File.WriteAllText(Path.Combine(App.MovieFolder!, "Vertigo.1958.mkv"), "loose vertigo");
        Reload();
        Wait(() => Row("Unsorted Files") is not null, "the Unsorted Files row to appear");
        SelectRow("Unsorted Files"); // opens the loose files straight away
        Wait(() => ById(Main, "lstMovieFiles") is not null, "the loose files to be listed");

        string log = RunCommand("Process", "Casablanca.1942.mkv");

        Assert.Equal("loose casablanca", File.ReadAllText(Path.Combine(App.MovieFolder!, "Casablanca (1942)", "Casablanca.mkv")));
        Assert.Equal("loose vertigo", File.ReadAllText(Path.Combine(App.MovieFolder!, "Vertigo.1958.mkv"))); // still loose, untouched
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }
}
