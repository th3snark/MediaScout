using FlaUI.Core.AutomationElements;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// Process and Strip on SEVERAL seasons or episodes selected together (their own context menus), and the panels' "All" buttons.
// The show has three seasons and season 1 has three episodes, so a selection can leave something out.
[Trait("Area", "PanelProcess")]
public class TvPanelMultiSelectTests : TvTestBase
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
    private static readonly string[] Episodes = ["Multi.Show.S01E01", "Multi.Show.S01E02", "Multi.Show.S01E03"];

    public TvPanelMultiSelectTests(AppFixture app) : base(app)
    {
    }

    /// <summary>The name an episode row actually shows (it is not the bare file name), found by its S01E0n tag.</summary>
    private string EpisodeRow(int number) => ListNames("lstEpisodes").First(n => n.Contains($"S01E0{number}", StringComparison.OrdinalIgnoreCase));

    private string SeasonFolder(string season) => Path.Combine(App.LibraryFolder!, MultiShow, season);

    /// <summary>An episode's metadata (.nfo) and thumbnail (.tbn) next to its video, and a folder image per season.</summary>
    private void PlantSidecars()
    {
        foreach (string season in new[] { "Season 01", "Season 02", "Season 03" })
        {
            File.WriteAllBytes(Path.Combine(SeasonFolder(season), "folder.jpg"), OnePixelPng);
            foreach (string video in Directory.GetFiles(SeasonFolder(season), "*.mkv"))
            {
                string stem = Path.GetFileNameWithoutExtension(video);
                File.WriteAllText(Path.Combine(SeasonFolder(season), stem + ".nfo"), "<?xml version=\"1.0\" encoding=\"utf-8\"?><episodedetails><title>x</title></episodedetails>");
                File.WriteAllBytes(Path.Combine(SeasonFolder(season), stem + ".tbn"), OnePixelPng);
            }
        }
    }

    private void OpenMultiShow(bool plant = false)
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        if (plant)
        {
            PlantSidecars();
        }

        OpenSeasons(MultiShow);
    }

    [UiFact]
    public void ProcessingTwoSelectedSeasons_LeavesTheThirdAlone()
    {
        OpenMultiShow();

        string log = RunCommand("Process", "Season 01", "Season 02");

        string[] videos = MultiShowVideos();
        Assert.Equal(5, videos.Length);
        Assert.Equal(4, videos.Count(v => v.Contains("x0", StringComparison.Ordinal))); // 1x01, 1x02, 1x03 and 2x01
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S03E01.mkv", StringComparison.Ordinal)); // season 3 untouched
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void StrippingTwoSelectedSeasons_AsksFirst_AndLeavesTheThirdAlone()
    {
        OpenMultiShow(plant: true);

        string question = DeclineCommand("Strip", MessageCaptions.Strip, "Season 01", "Season 02");
        Assert.Contains(MultiShow, question); // the prompt names the show in its text
        Assert.True(File.Exists(Path.Combine(SeasonFolder("Season 01"), "Multi.Show.S01E01.nfo")), "No must strip nothing");

        RunConfirmedCommand("Strip", MessageCaptions.Strip, "Season 01", "Season 02");

        foreach (string season in new[] { "Season 01", "Season 02" })
        {
            Assert.False(File.Exists(Path.Combine(SeasonFolder(season), "folder.jpg")), $"{season} folder image should be stripped");
            Assert.Empty(Directory.GetFiles(SeasonFolder(season), "*.nfo"));
            Assert.Empty(Directory.GetFiles(SeasonFolder(season), "*.tbn"));
        }

        Assert.True(File.Exists(Path.Combine(SeasonFolder("Season 03"), "folder.jpg")), "the unselected season keeps its image");
        Assert.True(File.Exists(Path.Combine(SeasonFolder("Season 03"), "Multi.Show.S03E01.nfo")));
        Assert.Equal(5, MultiShowVideos().Length); // never a video
    }

    [UiFact]
    public void ProcessingTwoSelectedEpisodes_LeavesTheThirdAlone()
    {
        OpenMultiShow();
        OpenEpisodes("Season 01");

        string log = RunCommand("Process", EpisodeRow(1), EpisodeRow(2));

        string[] videos = MultiShowVideos();
        Assert.Equal(5, videos.Length);
        Assert.Equal(2, videos.Count(v => v.Contains("1x0", StringComparison.Ordinal)));
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S01E03.mkv", StringComparison.Ordinal)); // not selected
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S02E01.mkv", StringComparison.Ordinal));
        Assert.DoesNotContain("[ERR]", log);
        Assert.False(AnyDialogOpen());
    }

    [UiFact]
    public void StrippingTwoSelectedEpisodes_LeavesTheThirdsSidecarsAlone()
    {
        OpenMultiShow(plant: true);
        OpenEpisodes("Season 01");

        RunConfirmedCommand("Strip", MessageCaptions.Strip, EpisodeRow(1), EpisodeRow(2));

        foreach (string episode in Episodes[..2])
        {
            Assert.False(File.Exists(Path.Combine(SeasonFolder("Season 01"), episode + ".nfo")));
            Assert.False(File.Exists(Path.Combine(SeasonFolder("Season 01"), episode + ".tbn")));
        }

        Assert.True(File.Exists(Path.Combine(SeasonFolder("Season 01"), Episodes[2] + ".nfo")));
        Assert.True(File.Exists(Path.Combine(SeasonFolder("Season 01"), Episodes[2] + ".tbn")));
        Assert.Equal(5, MultiShowVideos().Length);
    }

    [UiFact]
    public void ProcessAllEpisodes_ProcessesEveryEpisodeOfThatSeasonOnly()
    {
        OpenMultiShow();
        OpenEpisodes("Season 01");
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());

        ById(Main, "btnProcessAllEpisodes")!.AsButton().Invoke();
        Wait(() => FinishedRuns(App.LogText()) > before, "Process All Episodes to finish", 30);

        string[] videos = MultiShowVideos();
        Assert.Equal(3, videos.Count(v => v.Contains("1x0", StringComparison.Ordinal))); // all three of season 1
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S02E01.mkv", StringComparison.Ordinal));
        Assert.Contains(videos, v => v.EndsWith("Multi.Show.S03E01.mkv", StringComparison.Ordinal));
        Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
    }

    [UiFact]
    public void StripAllSeasons_AsksFirst_AndStripsEverySeasonOfTheShow()
    {
        OpenMultiShow(plant: true);

        ById(Main, "btnStripAllSeasons")!.AsButton().Invoke();
        Window ask = Dialog(MessageCaptions.Strip);
        Assert.Contains(MultiShow, AllText(ask));
        int offset = App.LogText().Length;
        int before = FinishedRuns(App.LogText());
        Press(ask, "Yes");
        Wait(() => FinishedRuns(App.LogText()) > before, "Strip All Seasons to finish", 30);

        foreach (string season in new[] { "Season 01", "Season 02", "Season 03" })
        {
            Assert.Empty(Directory.GetFiles(SeasonFolder(season), "*.nfo"));
            Assert.Empty(Directory.GetFiles(SeasonFolder(season), "*.tbn"));
            Assert.False(File.Exists(Path.Combine(SeasonFolder(season), "folder.jpg")));
        }

        Assert.Equal(5, MultiShowVideos().Length);
        Assert.DoesNotContain("[ERR]", App.LogText()[offset..]);
    }
}
