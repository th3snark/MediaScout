using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

// "Move Unsorted Files": a video sitting loose in the library root is matched by its file name, moved into a folder of its own and
// renamed. This moves real files, so the cases that matter most are the ones where something is already in the way.
[Trait("Area", "MoveUnsorted")]
public class MovieMoveUnsortedTests : MovieTestBase
{
    private const string Bucket = "Unsorted Files";

    public MovieMoveUnsortedTests(AppFixture app) : base(app)
    {
    }

    private string LooseFile(string name, string content)
    {
        string path = Path.Combine(App.MovieFolder!, name);
        File.WriteAllText(path, content);
        return path;
    }

    private void ScriptCasablanca() =>
        App.WriteScript(new FakeMetadataScript
        {
            Movies = new Dictionary<string, FakeMetadataScript.MovieEntry> { ["10"] = new() { Title = "Casablanca", Year = "1942", ReleaseDate = "1942-11-26" } },
            FileMatches = new Dictionary<string, string> { ["Casablanca"] = "10" }
        });

    private void ProcessBucket()
    {
        Reload();
        Wait(() => Row(Bucket) is not null, "the Unsorted Files row to appear");
        RunCommand("Process", Bucket);
    }

    [UiFact]
    public void ALooseMovieFile_IsMovedIntoItsOwnFolder_AndRenamed()
    {
        ResetLibrary();
        ScriptCasablanca();
        string loose = LooseFile("Casablanca.1942.mkv", "loose casablanca");

        ProcessBucket();
        App.Screenshot("move-unsorted-movie");

        Assert.False(File.Exists(loose), "the loose file must have moved");
        Assert.Equal("loose casablanca", File.ReadAllText(Path.Combine(App.MovieFolder!, "Casablanca (1942)", "Casablanca.mkv")));
        Assert.True(File.Exists(Path.Combine(App.MovieFolder!, "Heat", "Heat.1080p.mkv")), "other movies are untouched");
        Assert.False(AnyDialogOpen(), "a batch move must not interrupt with a dialog");
    }

    // The dangerous one: the loose file has exactly the name of a file already in the movie's folder. Neither may be lost, and
    // nothing may pop up asking whether to overwrite.
    [UiFact]
    public void ALooseFile_WithTheSameNameAsOneAlreadyInTheMovieFolder_KeepsBothVideos()
    {
        ResetLibrary();
        ScriptCasablanca();
        string existing = Path.Combine(App.MovieFolder!, "Casablanca (1942)");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "Casablanca.mkv"), "already there");
        LooseFile("Casablanca.mkv", "the loose one");

        ProcessBucket();

        string[] contents = [.. Directory.GetFiles(App.MovieFolder!, "*.mkv", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(App.MovieFolder!, f).StartsWith("Casablanca", StringComparison.Ordinal))
            .Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
        Assert.Equal(["already there", "the loose one"], contents);
        Assert.False(AnyDialogOpen(), "no overwrite question may interrupt a batch");
    }

    [UiFact]
    public void WithMoveUnsortedFilesOff_ALooseFileStaysInTheLibraryRoot()
    {
        ResetLibrary();
        ScriptCasablanca();
        LooseFile("Casablanca.1942.mkv", "loose casablanca");
        try
        {
            WithSettingsTab("Movies", "chkMoveMovieFiles", d => SetChecked(d, "chkMoveMovieFiles", false));
            Assert.Equal("False", App.SavedSetting("MoveMovieFiles"));

            ProcessBucket();

            Assert.False(Directory.Exists(Path.Combine(App.MovieFolder!, "Casablanca (1942)")), "no folder may be made when moving is off");
            string[] loose = [.. Directory.GetFiles(App.MovieFolder!, "*.mkv").Select(File.ReadAllText)];
            Assert.Equal(["loose casablanca"], loose); // still there, in the root, whatever it is now called
        }
        finally
        {
            WithSettingsTab("Movies", "chkMoveMovieFiles", d => SetChecked(d, "chkMoveMovieFiles", true));
        }

        Assert.Equal("True", App.SavedSetting("MoveMovieFiles"));
    }
}
