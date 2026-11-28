using FlaUI.Core.AutomationElements;
using Xunit;

namespace MediaScout.UiTests;

[Trait("Area", "Reload")]
public class MovieReloadTests : MovieTestBase
{
    public MovieReloadTests(AppFixture app) : base(app)
    {
    }

    [UiFact]
    public void MovieFoldersRenamedDeletedAndAddedOutsideTheApp_FollowReloadAll()
    {
        ResetLibrary();

        Directory.Move(ShowFolder(TestLibrary.MovieWithOverrides), ShowFolder("Heat Renamed"));
        Directory.Delete(ShowFolder(TestLibrary.MovieIgnored), recursive: true);
        Directory.CreateDirectory(ShowFolder("Fresh Movie"));
        File.WriteAllText(Path.Combine(ShowFolder("Fresh Movie"), "Fresh.Movie.mkv"), "movie");
        Reload();

        Wait(() => Row("Heat Renamed") is not null && Row("Fresh Movie") is not null && Row(TestLibrary.MovieIgnored) is null, "the movie list to follow the disk");
        Assert.Null(Row(TestLibrary.MovieWithOverrides));
        Wait(() => Badge("Heat Renamed").Contains("has its own naming formats"), "the overrides to travel with the folder");
        Assert.Equal(string.Empty, Badge("Fresh Movie"));
    }

    [UiFact]
    public void MoviesGroupedInGenreFolders_AreListedFlat_NotTheGenreFolder()
    {
        ResetLibrary();

        // Kodi-style grouping: Movies\Action\Heat, Movies\Action\Brazil. The genre folder must not appear as a movie.
        string genre = ShowFolder("Action");
        Directory.CreateDirectory(genre);
        Directory.Move(ShowFolder(TestLibrary.MovieWithOverrides), Path.Combine(genre, TestLibrary.MovieWithOverrides));
        Directory.Move(ShowFolder(TestLibrary.MoviePlain), Path.Combine(genre, TestLibrary.MoviePlain));
        Reload();

        Wait(() => Row(TestLibrary.MovieWithOverrides) is not null && Row(TestLibrary.MoviePlain) is not null, "the movies under the genre folder to be listed");
        Assert.Null(Row("Action"));
        Assert.NotNull(Row(TestLibrary.MovieIgnored)); // a movie still directly in the root sits beside them
        Wait(() => Badge(TestLibrary.MovieWithOverrides).Contains("has its own naming formats"), "the overrides to follow the movie into the genre folder");
    }

    [UiFact]
    public void ReloadingOneMovie_PicksUpMetadataChangedOutsideTheApp()
    {
        ResetLibrary();
        Assert.Contains("has its own naming formats", Badge(TestLibrary.MovieWithOverrides));

        SetSavedId(TestLibrary.MovieWithOverrides, "99");
        ContextMenu(TestLibrary.MovieWithOverrides, "Reload");

        Wait(() => Badge(TestLibrary.MovieWithOverrides).Contains("are ignored"), "the badge to say the overrides are now ignored");
    }

    [UiFact]
    public void ReloadingOneMovie_ShowsTheNewerMetadataFile_NotAStaleOneFromTheOtherFormat()
    {
        ResetLibrary();
        string folder = ShowFolder(TestLibrary.MoviePlain);

        // An old mymovies.xml left from when that format was on (Vertigo), then a re-match saved by the Kodi format since (Psycho).
        string xml = Path.Combine(folder, "mymovies.xml");
        File.WriteAllText(xml, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Title><TMDbId>426</TMDbId><LocalTitle>Stale Vertigo</LocalTitle><ProductionYear>1958</ProductionYear></Title>");
        File.SetLastWriteTimeUtc(xml, DateTime.UtcNow.AddDays(-30));
        string nfo = Path.Combine(folder, "movie.nfo");
        File.WriteAllText(nfo, "<?xml version=\"1.0\" encoding=\"utf-8\"?><movie><id>539</id><title>Fresh Psycho</title><year>1960</year></movie>");
        File.SetLastWriteTimeUtc(nfo, DateTime.UtcNow);
        ContextMenu(TestLibrary.MoviePlain, "Reload");

        // The detail panel (not the list row, which keeps the folder's name) shows what was loaded.
        SelectRow(TestLibrary.MoviePlain);
        Wait(() => ById(Main, "txtMovieTitle")?.AsTextBox().Text == "Fresh Psycho", "the detail panel to show the newer movie.nfo's title");
    }
}
