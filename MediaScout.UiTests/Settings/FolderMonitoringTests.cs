using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

// Folder monitoring: a video that lands in the monitored "drop box" folder is processed on its own, but only while monitoring is
// switched on. Monitoring is turned on through the Settings dialog (Folder Monitoring tab) and always turned off again, because one
// app is shared by the whole suite.
[Trait("Area", "FolderMonitoring")]
public class FolderMonitoringTests : TvTestBase
{
    public FolderMonitoringTests(AppFixture app) : base(app)
    {
    }

    private string TvDropBox => Path.Combine(App.DataRoot, "DropBox-TV");

    private string MovieDropBox => Path.Combine(App.DataRoot, "DropBox-Movies");

    private int Autoruns() => Count(App.LogText(), "Autorun:");

    /// <summary>Points the TV or Movies drop box at a folder and ticks (or unticks) its monitoring box.</summary>
    private void SetMonitoring(bool tv, string folder, bool on) =>
        WithSettingsTab("Folder Monitoring", tv ? "chkTVFSWatcher" : "chkMovieFSWatcher", settings =>
        {
            string box = tv ? "txtTVDropBox" : "txtMovieDropBox";
            string check = tv ? "chkTVFSWatcher" : "chkMovieFSWatcher";
            EnterText(settings, box, folder);
            SetChecked(settings, check, on);
        });

    /// <summary>Whatever a test did, leaves monitoring off and both drop boxes blank, and the folders gone.</summary>
    private void StopMonitoring()
    {
        foreach ((bool tv, string folder) in new[] { (true, TvDropBox), (false, MovieDropBox) })
        {
            Directory.CreateDirectory(folder); // the tick box is only enabled while its folder exists
            SetMonitoring(tv, folder, false);
            WithSettingsTab("Folder Monitoring", tv ? "chkTVFSWatcher" : "chkMovieFSWatcher", settings => EnterText(settings, tv ? "txtTVDropBox" : "txtMovieDropBox", string.Empty));
            Directory.Delete(folder, true);
        }
    }

    private void ScriptDropBoxTitles() =>
        App.WriteScript(new FakeMetadataScript
        {
            Tv = new Dictionary<string, FakeMetadataScript.TvEntry>
            {
                ["4"] = new()
                {
                    SeriesName = "Dark Matter",
                    FirstAired = "2024-05-08",
                    Episodes = [new() { Season = 1, Episode = 1, Title = "Awake", Aired = "2024-05-08" }, new() { Season = 1, Episode = 2, Title = "Asleep", Aired = "2024-05-15" }]
                }
            },
            Movies = new Dictionary<string, FakeMetadataScript.MovieEntry>
            {
                ["10"] = new() { Title = "Casablanca", Year = "1942", ReleaseDate = "1942-11-26" }
            },
            FileMatches = new Dictionary<string, string> { ["Dark.Matter"] = "4", ["Casablanca"] = "10" }
        });

    private static string[] Tree(string folder) =>
        [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(folder, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];

    private string EpisodeOne => Path.Combine(TvDropBox, "Dark Matter (2024)", "Dark Matter - Season 1", "Dark Matter - 1x01 - Awake.mkv");

    [UiFact]
    public void ADroppedEpisode_IsProcessedOnce_WhileMonitoringIsOn_AndLeftAloneWhenItIsOff()
    {
        ResetLibrary();
        ScriptDropBoxTitles();
        Directory.CreateDirectory(TvDropBox);
        try
        {
            SetMonitoring(true, TvDropBox, true);
            int runsBefore = Autoruns();
            int offset = App.LogText().Length;

            File.WriteAllText(Path.Combine(TvDropBox, "Dark.Matter.S01E01.mkv"), "dropped one");

            Wait(() => File.Exists(EpisodeOne), $"the dropped episode to be processed: {string.Join(" | ", Tree(TvDropBox))}", 20);
            Thread.Sleep(2500); // the extra events a new file raises must not run it again
            string log = App.LogText()[offset..];
            Assert.Equal("dropped one", File.ReadAllText(EpisodeOne));
            Assert.Equal(runsBefore + 1, Autoruns());
            Assert.DoesNotContain("[ERR]", log);
            Assert.Equal(["Dark Matter (2024)", @"Dark Matter (2024)\Dark Matter - Season 1", @"Dark Matter (2024)\Dark Matter - Season 1\Dark Matter - 1x01 - Awake.mkv"], Tree(TvDropBox));
            Assert.Equal(4, Directory.GetDirectories(App.LibraryFolder!).Length); // the scratch library itself was never touched
            Assert.False(AnyDialogOpen());

            SetMonitoring(true, TvDropBox, false);
            string second = Path.Combine(TvDropBox, "Dark.Matter.S01E02.mkv");
            File.WriteAllText(second, "dropped two");
            Thread.Sleep(3000);
            Assert.True(File.Exists(second), "with monitoring off the file must stay exactly as dropped");
            Assert.Equal(runsBefore + 1, Autoruns());
        }
        finally
        {
            StopMonitoring();
        }
    }

    [UiFact]
    public void ADroppedFileThatIsNotAVideo_IsIgnored()
    {
        ResetLibrary();
        ScriptDropBoxTitles();
        Directory.CreateDirectory(TvDropBox);
        try
        {
            SetMonitoring(true, TvDropBox, true);
            int runsBefore = Autoruns();

            string note = Path.Combine(TvDropBox, "Dark.Matter.S01E01.txt");
            File.WriteAllText(note, "not a video");
            Thread.Sleep(3000);

            Assert.True(File.Exists(note));
            Assert.Equal(runsBefore, Autoruns());
            Assert.Equal(["Dark.Matter.S01E01.txt"], Tree(TvDropBox));
        }
        finally
        {
            StopMonitoring();
        }
    }

    [UiFact]
    public void ADroppedMovie_IsProcessedOnce_WhileMovieMonitoringIsOn()
    {
        ResetLibrary();
        ScriptDropBoxTitles();
        Directory.CreateDirectory(MovieDropBox);
        try
        {
            SetMonitoring(false, MovieDropBox, true);
            int runsBefore = Autoruns();
            int offset = App.LogText().Length;

            File.WriteAllText(Path.Combine(MovieDropBox, "Casablanca.1942.mkv"), "dropped movie");

            string processed = Path.Combine(MovieDropBox, "Casablanca (1942)", "Casablanca.mkv");
            Wait(() => File.Exists(processed), $"the dropped movie to be processed: {string.Join(" | ", Tree(MovieDropBox))}", 20);
            Thread.Sleep(2500);
            Assert.Equal("dropped movie", File.ReadAllText(processed));
            Assert.Equal(runsBefore + 1, Autoruns());
            Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
            Assert.False(File.Exists(Path.Combine(MovieDropBox, "Casablanca.1942.mkv")));
        }
        finally
        {
            StopMonitoring();
        }
    }

    [UiFact]
    public void ClearingTheDropBox_PausesMonitoring_AndNamingAFolderAgainResumesIt()
    {
        ResetLibrary();
        ScriptDropBoxTitles();
        Directory.CreateDirectory(TvDropBox);
        try
        {
            SetMonitoring(true, TvDropBox, true);

            // Blank the folder while monitoring is ticked: the app must carry on (it used to crash), and nothing is watched meanwhile.
            WithSettingsTab("Folder Monitoring", "txtTVDropBox", settings => EnterText(settings, "txtTVDropBox", string.Empty));
            Assert.NotNull(Row(TestLibrary.Plain));
            int runsBefore = Autoruns();
            File.WriteAllText(Path.Combine(TvDropBox, "Dark.Matter.S01E01.mkv"), "dropped while paused");
            Thread.Sleep(2500);
            Assert.Equal(runsBefore, Autoruns());
            Assert.True(File.Exists(Path.Combine(TvDropBox, "Dark.Matter.S01E01.mkv")));

            // Naming a folder again picks monitoring back up: the tick box is still ticked, so the folder is watched at once.
            WithSettingsTab("Folder Monitoring", "chkTVFSWatcher", settings => EnterText(settings, "txtTVDropBox", TvDropBox));
            File.WriteAllText(Path.Combine(TvDropBox, "Dark.Matter.S01E02.mkv"), "dropped after resuming");
            Wait(() => Directory.GetFiles(TvDropBox, "*1x02*", SearchOption.AllDirectories).Length == 1, $"the episode dropped after resuming to be processed: {string.Join(" | ", Tree(TvDropBox))}", 20);
        }
        finally
        {
            StopMonitoring();
        }
    }
}
