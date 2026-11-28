using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

// The Seasons, Episodes and Movie Files panels have a Details view (a DataGrid) beside the tile gallery, with its own copy of each
// right-click menu that is kept in step with the gallery's by hand. These repeat the commands there. The view is one saved,
// app-wide setting, so every test puts it back to Large.
[Trait("Area", "DetailsView")]
public class TvDetailsViewTests : TvTestBase
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public TvDetailsViewTests(AppFixture app) : base(app)
    {
    }

    private void InDetailsView(Action body)
    {
        try
        {
            body();
        }
        finally
        {
            SetGalleryMode("Large");
        }
    }

    // A tile's accessible name is its row name (the nested text elements are not exposed for the icon views).
    private string[] TileNames(string listId) =>
        [.. ById(Main, listId)!.FindAllDescendants(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem)).Select(i => i.Name ?? string.Empty)];

    // Unpadded folder names sort as text on disk (1, 10, 11, 2); every view must show them by season number, Specials last.
    [UiFact]
    public void TheSeasons_AreOrderedByNumber_InEveryView_WithSpecialsLast()
    {
        ResetLibrary();
        string folder = Path.Combine(App.LibraryFolder!, MultiShow);
        string[] seasons = ["Season 1 (1988)", "Season 10 (2012)", "Season 11 (2016)", "Season 2 (1988)", "Specials", "Season 3 (1989)"];
        foreach (string season in seasons)
        {
            Directory.CreateDirectory(Path.Combine(folder, season));
            File.WriteAllText(Path.Combine(folder, season, "Multi.Show.S01E01.mkv"), "episode");
        }

        File.WriteAllText(Path.Combine(folder, "tvshow.nfo"), "<?xml version=\"1.0\" encoding=\"utf-8\"?><tvshow><id>5</id><title>Multi Show</title></tvshow>");
        Reload();
        Wait(() => Row(MultiShow) is not null, "the Multi Show to be listed");
        OpenSeasons(MultiShow);

        string[] expected = ["Season 1 (1988)", "Season 2 (1988)", "Season 3 (1989)", "Season 10 (2012)", "Season 11 (2016)", "Specials"];
        InDetailsView(() =>
        {
            foreach (string mode in new[] { "Large", "Small" })
            {
                SetGalleryMode(mode);
                Wait(() => ById(Main, "lstSeasons") is not null, $"the {mode} season tiles to appear");
                Assert.Equal(expected, TileNames("lstSeasons"));
            }

            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgSeasonsDetails") is not null, "the Seasons grid to appear");
            Assert.Equal(expected, GridNames("dgSeasonsDetails"));
        });
    }

    [UiFact]
    public void TheSeasonsGrid_ListsTheSeasons_AndProcessesOneSelectedSeason()
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        OpenSeasons(MultiShow);
        InDetailsView(() =>
        {
            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgSeasonsDetails") is not null, "the Seasons grid to appear");
            Assert.Contains("Season 01", GridNames("dgSeasonsDetails"));

            string log = RunCommand("Process", "Season 01");

            string[] videos = MultiShowVideos();
            Assert.Equal(3, videos.Count(v => v.Contains("1x0", StringComparison.Ordinal)));
            Assert.Contains(videos, v => v.EndsWith("Multi.Show.S02E01.mkv", StringComparison.Ordinal));
            Assert.Contains(videos, v => v.EndsWith("Multi.Show.S03E01.mkv", StringComparison.Ordinal));
            Assert.DoesNotContain("[ERR]", log);
            Assert.False(AnyDialogOpen());
        });
    }

    [UiFact]
    public void TheSeasonsGrid_StripsOneSelectedSeason_AndLeavesTheOthersAlone()
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        foreach (string season in new[] { "Season 01", "Season 02", "Season 03" })
        {
            string folder = Path.Combine(App.LibraryFolder!, MultiShow, season);
            File.WriteAllBytes(Path.Combine(folder, "folder.jpg"), OnePixelPng);
        }

        OpenSeasons(MultiShow);
        InDetailsView(() =>
        {
            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgSeasonsDetails") is not null, "the Seasons grid to appear");

            string stripLog = RunConfirmedCommand("Strip", MessageCaptions.Strip, "Season 01");
            string images = string.Join(", ", new[] { "Season 01", "Season 02", "Season 03" }.Select(s => s + "=" + File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, s, "folder.jpg"))));
            Assert.True(!File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 01", "folder.jpg")), "images after Strip: " + images + ". Log: " + stripLog);

            Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 02", "folder.jpg")), "an unselected season keeps its image");
            Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 03", "folder.jpg")), "an unselected season keeps its image");
            Assert.Equal(5, MultiShowVideos().Length);
        });
    }

    // The grid has one right-click menu for any selection; with several rows selected it must act on all of them, as the tiles' does.
    [UiFact]
    public void TheSeasonsGrid_ProcessesSeveralSelectedSeasons_AndLeavesTheOtherAlone()
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        OpenSeasons(MultiShow);
        InDetailsView(() =>
        {
            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgSeasonsDetails") is not null, "the Seasons grid to appear");

            string log = RunCommand("Process", "Season 02", "Season 03");

            string[] videos = MultiShowVideos();
            Assert.Contains(videos, v => v.Contains("2x01", StringComparison.Ordinal));
            Assert.Contains(videos, v => v.Contains("3x01", StringComparison.Ordinal));
            Assert.Equal(3, videos.Count(v => v.EndsWith("Multi.Show.S01E01.mkv", StringComparison.Ordinal) || v.EndsWith("Multi.Show.S01E02.mkv", StringComparison.Ordinal) || v.EndsWith("Multi.Show.S01E03.mkv", StringComparison.Ordinal)));
            Assert.DoesNotContain("[ERR]", log);
            Assert.False(AnyDialogOpen());
        });
    }

    [UiFact]
    public void TheSeasonsGrid_StripsSeveralSelectedSeasons_AndLeavesTheOtherAlone()
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        foreach (string season in new[] { "Season 01", "Season 02", "Season 03" })
        {
            File.WriteAllBytes(Path.Combine(App.LibraryFolder!, MultiShow, season, "folder.jpg"), OnePixelPng);
        }

        OpenSeasons(MultiShow);
        InDetailsView(() =>
        {
            SetGalleryMode("Details");
            Wait(() => ById(Main, "dgSeasonsDetails") is not null, "the Seasons grid to appear");

            string log = RunConfirmedCommand("Strip", MessageCaptions.Strip, "Season 01", "Season 02");

            Assert.False(File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 01", "folder.jpg")), "Season 01 keeps its image. Log: " + log);
            Assert.False(File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 02", "folder.jpg")), "Season 02 keeps its image. Log: " + log);
            Assert.True(File.Exists(Path.Combine(App.LibraryFolder!, MultiShow, "Season 03", "folder.jpg")), "the unselected season keeps its image");
            Assert.Equal(5, MultiShowVideos().Length);
        });
    }

    [UiFact]
    public void TheEpisodesGrid_ProcessesOneSelectedEpisode()
    {
        ResetLibrary();
        ScriptMultiShow(extras: true);
        CreateMultiShow(extras: true);
        OpenSeasons(MultiShow);
        InDetailsView(() =>
        {
            SetGalleryMode("Details");
            OpenEpisodes("Season 01");
            Wait(() => ById(Main, "dgEpisodesDetails") is not null, "the Episodes grid to appear");
            string first = GridNames("dgEpisodesDetails").First(n => n.Contains("S01E01", StringComparison.OrdinalIgnoreCase));

            string log = RunCommand("Process", first);

            string[] videos = MultiShowVideos();
            Assert.Equal(1, videos.Count(v => v.Contains("1x01", StringComparison.Ordinal)));
            Assert.Contains(videos, v => v.EndsWith("Multi.Show.S01E02.mkv", StringComparison.Ordinal));
            Assert.Contains(videos, v => v.EndsWith("Multi.Show.S01E03.mkv", StringComparison.Ordinal));
            Assert.DoesNotContain("[ERR]", log);
            Assert.False(AnyDialogOpen());
        });
    }
}
