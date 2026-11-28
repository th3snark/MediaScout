using MediaScout.TestServices;

namespace MediaScout.UiTests;

/// <summary>The Movies tab plus scripted movie metadata and a way to run Process on chosen movies and wait for it.</summary>
public abstract class MovieTestBase : UiTestBase
{
    // Every Process run ends with "<what it was doing>: Done" (selected / several / all use different names).

    protected MovieTestBase(AppFixture app) : base(app)
    {
    }

    protected override string PanelId => "movieListPanel";

    protected override string TabTitle => "Movies";

    protected override string Root => App.MovieFolder!;

    protected override string ExampleTitle => TestLibrary.MoviePlain;

    protected override void WriteSavedId(string name, string id) =>
        File.WriteAllText(Path.Combine(ShowFolder(name), "movie.nfo"),
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><movie><id>{id}</id><title>{name}</title></movie>");

    protected void ScriptMovies(int delayMs = 0, Action<Dictionary<string, FakeMetadataScript.MovieEntry>>? change = null)
    {
        Dictionary<string, FakeMetadataScript.MovieEntry> movies = new()
        {
            ["7"] = new() { Title = "Heat", Year = "1995", ReleaseDate = "1995-12-15" },
            ["8"] = new() { Title = "Alien", Year = "1979", ReleaseDate = "1979-05-25" },
            ["9"] = new() { Title = "Brazil", Year = "1985", ReleaseDate = "1985-02-20" }
        };
        change?.Invoke(movies);
        App.WriteScript(new FakeMetadataScript { DelayMs = delayMs, Movies = movies });
    }

    protected static readonly string[] AllMovies = [TestLibrary.MovieWithOverrides, TestLibrary.MovieIgnored, TestLibrary.MoviePlain, TestLibrary.MovieNeverFetched];

    /// <summary>Videos still under their scratch name ("Heat.1080p.mkv"): not renamed by any Process run.</summary>
    protected int OriginalVideoCount() => Directory.GetFiles(App.MovieFolder!, "*.1080p.mkv", SearchOption.AllDirectories).Length;

    /// <summary>Videos a Process run has renamed to the movie's title ("Heat.mkv").</summary>
    protected int ProcessedVideoCount() =>
        Directory.GetFiles(App.MovieFolder!, "*.mkv", SearchOption.AllDirectories).Count(f => Path.GetFileName(f) is "Heat.mkv" or "Alien.mkv" or "Brazil.mkv");

    protected int VideoCount() => Directory.GetFiles(App.MovieFolder!, "*.mkv", SearchOption.AllDirectories).Length;

    /// <summary>Movie folders that now carry a year, i.e. that a Process run has renamed ("Alien (1979)").</summary>
    protected int RenamedMovieFolderCount() => Directory.GetDirectories(App.MovieFolder!).Count(d => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(d), @"\(\d{4}\)$"));

    /// <summary>Runs Process from the context menu on the named movies and waits for the run to finish.</summary>
    protected string ProcessMovies(params string[] names) => RunCommand("Process", names);

    /// <summary>Every file and folder under the movie library, relative to it.</summary>
    protected string[] Tree() =>
        [.. Directory.EnumerateFileSystemEntries(App.MovieFolder!, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(App.MovieFolder!, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];
}
