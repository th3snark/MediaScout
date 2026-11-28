using FlaUI.Core.AutomationElements;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Process on movies through the real exe: scripted metadata, a scratch movie library, the app's own log as the witness.
[Trait("Area", "MovieProcess")]
public class MovieProcessTests : MovieTestBase
{
    public MovieProcessTests(AppFixture app) : base(app)
    {
    }

    private string Content(string relativePath) => File.ReadAllText(Path.Combine(App.MovieFolder!, relativePath));

    [UiFact]
    public void Process_AppliesAnActiveOverride_IgnoresAStaleOne_AndSkipsAnUnmatchedMovie()
    {
        ResetLibrary();
        ScriptMovies();

        string log = ProcessMovies(TestLibrary.MovieWithOverrides, TestLibrary.MovieIgnored, TestLibrary.MoviePlain, TestLibrary.MovieNeverFetched);
        App.Screenshot("process-movies");

        // Heat's override ("{0}") drops the year from its folder; the global "{0} ({1})" applies to the others.
        Assert.Equal("movie Heat", Content(Path.Combine("Heat", "Heat.mkv")));
        Assert.Equal("movie Alien", Content(Path.Combine("Alien (1979)", "Alien.mkv")));
        Assert.Equal("movie Brazil", Content(Path.Combine("Brazil (1985)", "Brazil.mkv")));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Alien (1979)", "mediascout.overrides.json")), "ignored overrides must stay on disk: " + string.Join(" | ", Tree()));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Heat", "mediascout.overrides.json")));

        // The movie that was never matched is skipped, not renamed.
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, TestLibrary.MovieNeverFetched, TestLibrary.MovieNeverFetched + ".1080p.mkv")));
        Assert.Contains("Skipped \"Unmatched Movie\"", log);

        Assert.Equal(1, Count(log, "Naming overrides ignored"));
        Assert.DoesNotContain("[ERR]", log);
    }

    [UiFact]
    public void ProcessingOneMovie_LeavesTheOthersAlone()
    {
        ResetLibrary();
        ScriptMovies();

        ProcessMovies(TestLibrary.MoviePlain);

        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Brazil (1985)", "Brazil.mkv")));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Heat", "Heat.1080p.mkv")), "an unselected movie must not be touched");
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Alien", "Alien.1080p.mkv")), "an unselected movie must not be touched");
    }

    // The app protects media itself: a movie renamed into a folder that already holds a file of the same name keeps both files.
    [UiFact]
    public void ARenameOntoAnExistingFolderAndFile_KeepsBothVideos_WithoutPrompting()
    {
        ResetLibrary();
        ScriptMovies();
        string existing = Path.Combine(App.MovieFolder!, "Brazil (1985)");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "Brazil.mkv"), "the file already there");
        Reload();

        string log = ProcessMovies(TestLibrary.MoviePlain);

        string[] contents = [.. Directory.GetFiles(App.MovieFolder!, "*.mkv", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(App.MovieFolder!, f).StartsWith("Brazil", StringComparison.Ordinal))
            .Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
        Assert.Equal(["movie Brazil", "the file already there"], contents);
        Assert.Equal("the file already there", Content(Path.Combine("Brazil (1985)", "Brazil.mkv")));
        Assert.False(AnyDialogOpen());
        Assert.DoesNotContain("[ERR]", log);
    }

    // Process All on the Movies tab first opens a dialog that searches every movie and lets the user choose a match or skip it.
    [UiFact]
    public void ProcessAll_ListsEveryMovie_SkipsTheUnmatchedOne_AndProcessesTheRest()
    {
        ResetLibrary();
        ScriptMovies();
        int doneBefore = Count(App.LogText(), "Processing All Movies: Done");

        Main.FindFirstDescendant(c => c.ByAutomationId("movieListPanel"))!.FindFirstDescendant(c => c.ByAutomationId("btnProcessAll"))!.AsButton().Invoke();
        Window dialog = Dialog(DialogNames.ProcessAllMoviesTitle);
        try
        {
            Wait(() => ById(dialog, "btnProcess") is not null, "the searches to finish and Process to be offered", 20);
            App.Screenshot("process-all-movies-dialog");
            // The movie names sit in the grid's search boxes, so read their values rather than element names.
            string[] names = [.. dialog.FindAllDescendants(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.Edit))
                .Select(e => e.Patterns.Value.PatternOrDefault?.Value.ValueOrDefault ?? string.Empty)];
            foreach (string movie in AllMovies)
            {
                Assert.Contains(movie, names);
            }

            Assert.Equal(OriginalVideoCount(), VideoCount());
            Press(dialog, "Process");
        }
        finally
        {
            CloseIfOpen(dialog);
        }

        Wait(() => Count(App.LogText(), "Processing All Movies: Done") > doneBefore, "Process All Movies to finish", 30);
        Assert.Equal("movie Heat", Content(Path.Combine("Heat", "Heat.mkv")));
        Assert.Equal("movie Alien", Content(Path.Combine("Alien (1979)", "Alien.mkv")));
        Assert.Equal("movie Brazil", Content(Path.Combine("Brazil (1985)", "Brazil.mkv")));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, TestLibrary.MovieNeverFetched, TestLibrary.MovieNeverFetched + ".1080p.mkv")), "the unmatched movie is skipped, not renamed");
        Assert.False(AnyDialogOpen());
    }

    // Closing the dialog without pressing Process must leave the library alone.
    [UiFact]
    public void ProcessAll_ClosedWithoutProcess_ChangesNothing()
    {
        ResetLibrary();
        ScriptMovies();
        string[] before = Tree();

        Main.FindFirstDescendant(c => c.ByAutomationId("movieListPanel"))!.FindFirstDescendant(c => c.ByAutomationId("btnProcessAll"))!.AsButton().Invoke();
        Window dialog = Dialog(DialogNames.ProcessAllMoviesTitle);
        Wait(() => ById(dialog, "btnProcess") is not null, "the searches to finish", 20);
        dialog.Close();
        Wait(() => App.FindWindowByTitle(DialogNames.ProcessAllMoviesTitle, TimeSpan.FromMilliseconds(300)) is null, "the dialog to close");

        Assert.Equal(before, Tree());
    }
}
