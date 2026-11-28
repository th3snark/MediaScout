using MediaScout.Helpers;
using MediaScout.TestServices;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "FetchStrip")]
public class MovieFetchStripTests : MovieTestBase
{
    public MovieFetchStripTests(AppFixture app) : base(app)
    {
    }

    private string Nfo(string movie) => File.ReadAllText(Path.Combine(ShowFolder(movie), "movie.nfo"));

    [UiFact]
    public void Fetch_WritesTheMetadata_SkipsAnUnmatchedMovie_AndRenamesNothing()
    {
        ResetLibrary();
        App.WriteScript(new FakeMetadataScript
        {
            Movies = new Dictionary<string, FakeMetadataScript.MovieEntry> { ["9"] = new() { Title = "Brazil Fetched", Year = "1985", ReleaseDate = "1985-02-20" } }
        });
        WithKodiMetadata(() =>
        {
            string log = RunCommand("Fetch", TestLibrary.MoviePlain, TestLibrary.MovieNeverFetched);

            Assert.Contains("Brazil Fetched", Nfo(TestLibrary.MoviePlain));
            Assert.Contains("Skipped \"Unmatched Movie\"", log);
            Assert.Contains("<title>Heat</title>", Nfo(TestLibrary.MovieWithOverrides)); // not selected: untouched

            Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.MoviePlain), "Brazil.1080p.mkv")), "Fetch must not rename: " + string.Join(" | ", Tree()));
            Assert.False(AnyDialogOpen(), "a batch Fetch must not interrupt with a dialog");
            Assert.DoesNotContain("[ERR]", log);
        });
    }

    [UiFact]
    public void Strip_RemovesTheMetadataOfTheSelectedMovies_ButNeverVideosOrOverrides()
    {
        ResetLibrary();
        foreach (string movie in new[] { TestLibrary.MovieWithOverrides, TestLibrary.MoviePlain, TestLibrary.MovieIgnored })
        {
            FetchStripSupport.Plant(ShowFolder(movie), "folder.jpg", "backdrop.jpg");
        }

        string question = DeclineCommand("Strip", MessageCaptions.Strip, TestLibrary.MovieWithOverrides, TestLibrary.MoviePlain);
        Assert.Contains("delete all Metadata and images", question);
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.MoviePlain), "movie.nfo")), "No must strip nothing");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.MoviePlain), "folder.jpg")), "No must strip nothing");

        string log = RunConfirmedCommand("Strip", MessageCaptions.Strip, TestLibrary.MovieWithOverrides, TestLibrary.MoviePlain);

        foreach (string movie in new[] { TestLibrary.MovieWithOverrides, TestLibrary.MoviePlain })
        {
            foreach (string gone in new[] { "movie.nfo", "folder.jpg", "backdrop.jpg" })
            {
                Assert.False(File.Exists(Path.Combine(ShowFolder(movie), gone)), $"{movie}\\{gone} should be stripped");
            }

            Assert.True(File.Exists(Path.Combine(ShowFolder(movie), movie + ".1080p.mkv")), "video files are never stripped");
        }

        Assert.True(File.Exists(OverridesFile(TestLibrary.MovieWithOverrides)), "naming overrides are not metadata");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.MovieIgnored), "movie.nfo")), "an unselected movie must not be touched");
        Assert.True(File.Exists(Path.Combine(ShowFolder(TestLibrary.MovieIgnored), "folder.jpg")), "an unselected movie must not be touched");
        Assert.False(AnyDialogOpen(), "nothing else may be asked");
        Assert.DoesNotContain("[ERR]", log);
    }
}
