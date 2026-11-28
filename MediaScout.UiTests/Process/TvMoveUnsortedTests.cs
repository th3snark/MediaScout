using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "MoveUnsorted")]
public class TvMoveUnsortedTests : TvTestBase
{
    private const string Bucket = "Unsorted Episodes";

    public TvMoveUnsortedTests(AppFixture app) : base(app)
    {
    }

    private void ScriptDarkMatter() =>
        App.WriteScript(new FakeMetadataScript
        {
            Tv = new Dictionary<string, FakeMetadataScript.TvEntry> { ["4"] = Show("Dark Matter", "2024-05-08", "Awake") },
            FileMatches = new Dictionary<string, string> { ["Dark.Matter"] = "4" }
        });

    private string LooseEpisode(string content)
    {
        string path = Path.Combine(App.LibraryFolder!, "Dark.Matter.S01E01.mkv");
        File.WriteAllText(path, content);
        return path;
    }

    private void ProcessBucket()
    {
        Reload();
        Wait(() => Row(Bucket) is not null, "the Unsorted Episodes row to appear");
        RunCommand("Process", Bucket);
    }

    [UiFact]
    public void ALooseEpisode_IsMovedIntoItsShowAndSeasonFolders_AndRenamed()
    {
        ResetLibrary();
        ScriptDarkMatter();
        string loose = LooseEpisode("loose episode");

        ProcessBucket();
        App.Screenshot("move-unsorted-tv");

        Assert.False(File.Exists(loose), "the loose file must have moved");
        Assert.Equal("loose episode", File.ReadAllText(Path.Combine(App.LibraryFolder!, "Dark Matter (2024)", "Dark Matter - Season 1", "Dark Matter - 1x01 - Awake.mkv")));
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Plain), "Season 01", "Slow.Horses.S01E01.mkv")), "other shows are untouched");
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void ALooseEpisode_WithTheSameNameAsAFileAlreadyInTheShowFolder_KeepsBothVideos()
    {
        ResetLibrary();
        ScriptDarkMatter();
        string existing = Path.Combine(App.LibraryFolder!, "Dark Matter (2024)");
        Directory.CreateDirectory(existing);
        File.WriteAllText(Path.Combine(existing, "Dark.Matter.S01E01.mkv"), "already there");
        LooseEpisode("the loose one");

        ProcessBucket();

        string[] contents = [.. Directory.GetFiles(App.LibraryFolder!, "*.mkv", SearchOption.AllDirectories)
            .Where(f => Path.GetRelativePath(App.LibraryFolder!, f).StartsWith("Dark Matter", StringComparison.Ordinal))
            .Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
        Assert.Equal(["already there", "the loose one"], contents);
        Assert.False(AnyDialogOpen(), "no overwrite question may interrupt a batch");
    }
}
