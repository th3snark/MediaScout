using FlaUI.Core.AutomationElements;
using MediaScout.Helpers;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

// Process (and Strip) on one season or one episode from the Seasons and Episodes panels, and on one movie file from the movie's
// file panel: each must touch only what was selected.
[Trait("Area", "PanelProcess")]
public class TvPanelProcessTests : TvTestBase
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public TvPanelProcessTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void ProcessingOneSeason_OnlyTouchesThatSeason()
    {
        ResetLibrary();
        ScriptMultiShow();
        CreateMultiShow();
        OpenSeasons(MultiShow);

        string log = RunCommand("Process", "Season 01");

        string[] videos = MultiShowVideos();
        App.Screenshot("process-one-season");
        Assert.Equal(3, videos.Length);
        Assert.Equal(2, videos.Count(v => v.Contains("1x0", StringComparison.Ordinal))); // both episodes of season 1 renamed
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S02E01.mkv", StringComparison.Ordinal)); // season 2 untouched
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void ProcessingOneEpisode_OnlyTouchesThatEpisode()
    {
        ResetLibrary();
        ScriptMultiShow();
        CreateMultiShow();
        OpenSeasons(MultiShow);
        OpenEpisodes("Season 01");
        string first = ListNames("lstEpisodes").First(n => n.Contains("S01E01", StringComparison.OrdinalIgnoreCase));

        string log = RunCommand("Process", first);

        string[] videos = MultiShowVideos();
        Assert.Equal(3, videos.Length);
        Assert.Equal(1, videos.Count(v => v.Contains("1x01", StringComparison.Ordinal))); // only that episode renamed
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S01E02.mkv", StringComparison.Ordinal));
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S02E01.mkv", StringComparison.Ordinal));
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void ProcessAllSeasons_ProcessesEverySeasonOfTheShow()
    {
        ResetLibrary();
        ScriptMultiShow();
        CreateMultiShow();
        OpenSeasons(MultiShow);
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());

        ById(Main, "btnProcessAllSeasons")!.AsButton().Invoke();
        Wait(() => FinishedRuns(App.LogText()) > before, "Process All Seasons to finish", 30);

        string[] videos = MultiShowVideos();
        Assert.Equal(3, videos.Length);
        Assert.All(videos, v => Assert.Contains("x0", v)); // 1x01, 1x02 and 2x01: none left under its scratch name
        Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
    }

    [UiFact]
    public void StrippingOneEpisode_RemovesOnlyItsSidecars_NeverTheVideo()
    {
        ResetLibrary();
        CreateMultiShow();
        string season = Path.Combine(App.LibraryFolder!, MultiShow, "Season 01");
        foreach (string episode in new[] { "Multi.Show.S01E01", "Multi.Show.S01E02" })
        {
            File.WriteAllText(Path.Combine(season, episode + ".nfo"), "<?xml version=\"1.0\" encoding=\"utf-8\"?><episodedetails><title>x</title></episodedetails>");
            File.WriteAllBytes(Path.Combine(season, episode + ".tbn"), OnePixelPng);
        }

        OpenSeasons(MultiShow);
        OpenEpisodes("Season 01");
        string first = ListNames("lstEpisodes").First(n => n.Contains("S01E01", StringComparison.OrdinalIgnoreCase));

        string question = DeclineCommand("Strip", MessageCaptions.Strip, first);
        Assert.Contains(first, question); // the prompt names the episode in its text
        Assert.True(File.Exists(Path.Combine(season, "Multi.Show.S01E01.nfo")), "No must strip nothing");

        RunConfirmedCommand("Strip", MessageCaptions.Strip, first);

        Assert.False(File.Exists(Path.Combine(season, "Multi.Show.S01E01.nfo")));
        Assert.False(File.Exists(Path.Combine(season, "Multi.Show.S01E01.tbn")));
        Assert.True(File.Exists(Path.Combine(season, "Multi.Show.S01E02.nfo")), "the other episode keeps its metadata");
        Assert.True(File.Exists(Path.Combine(season, "Multi.Show.S01E02.tbn")));
        Assert.Equal(3, MultiShowVideos().Length);
    }

    [UiFact]
    public void ProcessingOneLooseEpisode_LeavesTheOtherLooseEpisodeAlone()
    {
        ResetLibrary();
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
            FileMatches = new Dictionary<string, string> { ["Dark.Matter"] = "4" }
        });
        File.WriteAllText(Path.Combine(App.LibraryFolder!, "Dark.Matter.S01E01.mkv"), "loose one");
        File.WriteAllText(Path.Combine(App.LibraryFolder!, "Dark.Matter.S01E02.mkv"), "loose two");
        Reload();
        Wait(() => Row("Unsorted Episodes") is not null, "the Unsorted Episodes row to appear");
        SelectRow("Unsorted Episodes"); // opens the loose episodes straight away
        Wait(() => ById(Main, "lstEpisodes") is not null, "the loose episodes to be listed");
        string first = ListNames("lstEpisodes").First(n => n.Contains("S01E01", StringComparison.OrdinalIgnoreCase));

        string log = RunCommand("Process", first);

        Assert.Equal("loose one", File.ReadAllText(Path.Combine(App.LibraryFolder!, "Dark Matter (2024)", "Dark Matter - Season 1", "Dark Matter - 1x01 - Awake.mkv")));
        Assert.Equal("loose two", File.ReadAllText(Path.Combine(App.LibraryFolder!, "Dark.Matter.S01E02.mkv"))); // still loose, untouched
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }
}
