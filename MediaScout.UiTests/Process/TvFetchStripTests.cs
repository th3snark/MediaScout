using MediaScout.Helpers;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "FetchStrip")]
public class TvFetchStripTests : TvTestBase
{
    public TvFetchStripTests(AppFixture app) : base(app)
    {
    }

    private string Nfo(string show) => File.ReadAllText(Path.Combine(ShowFolder(show), "tvshow.nfo"));

    [UiFact]
    public void Fetch_WritesTheMetadata_SkipsAnUnmatchedShow_AndRenamesNothing()
    {
        ResetLibrary();
        ScriptShows(tv => tv["3"] = Show("Slow Horses Fetched", "2022-04-01", "Failure's Contagious"));
        WithKodiMetadata(() =>
        {
            string log = RunCommand("Fetch", TestLibrary.Plain, TestLibrary.NeverFetched);

            Assert.Contains("Slow Horses Fetched", Nfo(TestLibrary.Plain));
            Assert.Contains("Skipped \"Never Fetched\"", log);
            Assert.Contains("<title>The Bridge</title>", Nfo(TestLibrary.WithOverrides)); // not selected: untouched

            // Fetch only gathers metadata: no folder or file is renamed.
            Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Plain), "Season 01", "Slow.Horses.S01E01.mkv")));
            Assert.True(Directory.Exists(ShowFolder(TestLibrary.NeverFetched)));
            Assert.False(AnyDialogOpen(), "a batch Fetch must not interrupt with a dialog");
            Assert.DoesNotContain("[ERR]", log);
        });
    }

    [UiFact]
    public void Strip_RemovesTheMetadataOfTheSelectedShows_ButNeverVideosOrOverrides()
    {
        ResetLibrary();
        foreach (string show in new[] { TestLibrary.WithOverrides, TestLibrary.Plain, TestLibrary.Ignored })
        {
            FetchStripSupport.Plant(ShowFolder(show), "folder.jpg", "banner.jpg");
        }

        // Strip asks first; No must leave everything as it was.
        string question = DeclineCommand("Strip", MessageCaptions.Strip, TestLibrary.WithOverrides, TestLibrary.Plain);
        Assert.Contains("delete all Metadata and images", question);
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Plain), "tvshow.nfo")), "No must strip nothing");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Plain), "folder.jpg")), "No must strip nothing");

        string log = RunConfirmedCommand("Strip", MessageCaptions.Strip, TestLibrary.WithOverrides, TestLibrary.Plain);

        foreach (string show in new[] { TestLibrary.WithOverrides, TestLibrary.Plain })
        {
            foreach (string gone in new[] { "tvshow.nfo", "folder.jpg", "banner.jpg" })
            {
                Assert.False(File.Exists(Path.Combine(ShowFolder(show), gone)), $"{show}\\{gone} should be stripped");
            }

            Assert.True(File.Exists(Path.Combine(ShowFolder(show), "Season 01", show.Replace(' ', '.') + ".S01E01.mkv")), "video files are never stripped");
        }

        Assert.True(File.Exists(OverridesFile(TestLibrary.WithOverrides)), "naming overrides are not metadata");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Ignored), "tvshow.nfo")), "an unselected show must not be touched");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.Ignored), "folder.jpg")), "an unselected show must not be touched");
        Assert.False(AnyDialogOpen(), "nothing else may be asked");
        Assert.DoesNotContain("[ERR]", log);
    }
}
