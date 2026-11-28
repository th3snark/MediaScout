using System.Text.RegularExpressions;
using FlaUI.Core.AutomationElements;
using MediaScout.TestServices;

namespace MediaScout.UiTests;

/// <summary>The TV Shows tab plus scripted series metadata (the library's three shows) and Process on chosen shows.</summary>
public abstract class TvTestBase : UiTestBase
{
    protected TvTestBase(AppFixture app) : base(app)
    {
    }

    protected static FakeMetadataScript.TvEntry Show(string name, string firstAired, string episodeTitle) => new()
    {
        SeriesName = name,
        FirstAired = firstAired,
        Episodes = [new() { Season = 1, Episode = 1, Title = episodeTitle, Aired = firstAired }]
    };

    protected void ScriptShows(Action<Dictionary<string, FakeMetadataScript.TvEntry>>? change = null, int delayMs = 0)
    {
        Dictionary<string, FakeMetadataScript.TvEntry> tv = new()
        {
            ["1"] = Show("The Bridge (2011)", "2011-09-21", "Pilot"),
            ["2"] = Show("Storyville", "2003-01-01", "First"),
            ["3"] = Show("Slow Horses", "2022-04-01", "Failure's Contagious")
        };
        change?.Invoke(tv);
        App.WriteScript(new FakeMetadataScript { DelayMs = delayMs, Tv = tv });
    }

    protected string ProcessShows(params string[] names) => RunCommand("Process", names);

    protected void PressProcessAll() =>
        Main.FindFirstDescendant(c => c.ByAutomationId("tvShowListPanel"))!.FindFirstDescendant(c => c.ByAutomationId("btnProcessAll"))!.AsButton().Invoke();

    /// <summary>Presses Process All and waits for the run to log that it is done; returns what the app logged during it.</summary>
    protected string ProcessAll(int seconds = 30)
    {
        int offset = App.LogText().Length;
        int before = Count(App.LogText(), "Processing All TV Shows: Done");
        PressProcessAll();
        Wait(() => Count(App.LogText(), "Processing All TV Shows: Done") > before, "Process All to finish", seconds);
        return App.LogText()[offset..];
    }

    /// <summary>Every file and folder under the TV library, relative to it.</summary>
    protected string[] TvTree() =>
        [.. Directory.EnumerateFileSystemEntries(App.LibraryFolder!, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(App.LibraryFolder!, p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];

    /// <summary>Episode files that a Process run has fully renamed ("Show - 1x01 - Title.mkv"), as opposed to the scratch "Show.S01E01.mkv".</summary>
    protected int ProcessedEpisodeCount() => Directory.GetFiles(App.LibraryFolder!, "*.mkv", SearchOption.AllDirectories).Count(f => Path.GetFileName(f).Contains("1x01", StringComparison.Ordinal));

    protected int VideoCount() => Directory.GetFiles(App.LibraryFolder!, "*.mkv", SearchOption.AllDirectories).Length;

    /// <summary>Show folders that now carry a year, i.e. that a Process run has renamed ("Slow Horses (2022)").</summary>
    protected int RenamedShowCount() => Directory.GetDirectories(App.LibraryFolder!).Count(d => Regex.IsMatch(Path.GetFileName(d), @"\(\d{4}\)$"));

    public const string MultiShow = "Multi Show";

    /// <summary>Adds a show with two seasons (S01 has two episodes, S02 one) to the scratch library and lists it; ResetLibrary must have run.</summary>
    protected void CreateMultiShow(bool extras = false)
    {
        string folder = Path.Combine(App.LibraryFolder!, MultiShow);
        List<(string Season, string File)> files = [("Season 01", "Multi.Show.S01E01.mkv"), ("Season 01", "Multi.Show.S01E02.mkv"), ("Season 02", "Multi.Show.S02E01.mkv")];
        if (extras)
        {
            // A third episode in season 1 and a whole third season, so a multi-selection can leave something out.
            files.AddRange([("Season 01", "Multi.Show.S01E03.mkv"), ("Season 03", "Multi.Show.S03E01.mkv")]);
        }

        foreach ((string season, string file) in files)
        {
            Directory.CreateDirectory(Path.Combine(folder, season));
            File.WriteAllText(Path.Combine(folder, season, file), "episode " + file);
        }

        File.WriteAllText(Path.Combine(folder, "tvshow.nfo"), "<?xml version=\"1.0\" encoding=\"utf-8\"?><tvshow><id>5</id><title>Multi Show</title></tvshow>");
        Reload();
        Wait(() => Row(MultiShow) is not null, "the Multi Show to be listed");
    }

    protected void ScriptMultiShow(bool extras = false) =>
        ScriptShows(tv =>
        {
            FakeMetadataScript.TvEntry show = new()
            {
                SeriesName = MultiShow,
                FirstAired = "2020-01-01",
                Episodes =
                [
                    new() { Season = 1, Episode = 1, Title = "Alpha", Aired = "2020-01-01" },
                    new() { Season = 1, Episode = 2, Title = "Beta", Aired = "2020-01-08" },
                    new() { Season = 2, Episode = 1, Title = "Gamma", Aired = "2021-01-01" }
                ]
            };
            if (extras)
            {
                show.Episodes.Add(new() { Season = 1, Episode = 3, Title = "Epsilon", Aired = "2020-01-15" });
                show.Episodes.Add(new() { Season = 3, Episode = 1, Title = "Delta", Aired = "2022-01-01" });
            }

            tv["5"] = show;
        });

    /// <summary>Right-click the show > Seasons: the Seasons panel replaces the show list.</summary>
    protected void OpenSeasons(string show)
    {
        ContextMenu(show, "Seasons");
        Wait(() => ById(Main, "lstSeasons") is not null, $"the Seasons panel to open. Visible text: {TranscriptText()}");
    }

    /// <summary>Right-click a season > Episodes: the Episodes panel replaces the Seasons panel.</summary>
    protected void OpenEpisodes(string season)
    {
        ContextMenu(season, "Episodes");
        // In the Details view the tile list is collapsed (out of the UIA tree) and the grid shows instead.
        Wait(() => ById(Main, "lstEpisodes") is not null || ById(Main, "dgEpisodesDetails") is not null, "the Episodes panel to open");
    }

    /// <summary>Video files under the multi-season show, relative to it.</summary>
    protected string[] MultiShowVideos() =>
        [.. Directory.GetFiles(Path.Combine(App.LibraryFolder!, MultiShow), "*.mkv", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Path.Combine(App.LibraryFolder!, MultiShow), f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase)];
}
