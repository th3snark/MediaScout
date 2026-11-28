using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MediaScout.Helpers;
using MediaScout.Models;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // Drives the real scouts over a scratch library (see ScoutHarness): the nearest automated stand-in for Process All.
    // Each test is a scenario from the manual-test list, so a regression shows up without opening the app.
    public class ScoutEndToEndTests
    {
        // Season folder globs: "Season 1" and the like exist before processing; the formats rename them.
        private static TVScoutOptions Formats(string folder = "{0}", string season = "Season {1}", string special = "Specials") =>
            ScoutHarness.TvOptions(o => { o.TVFolderNameFormat = folder; o.SeasonNameFormat = season; o.SpecialNameFormat = special; });

        [Fact]
        public async Task TheBridge_TitleAlreadyHasItsYear_FolderAndFilesKeepOneYear()
        {
            using ScoutHarness lib = new();
            lib.File(@"The Bridge\Season 4\The.Bridge.S04E01.mkv");
            TVShowXML show = ScoutHarness.Show("264", "The Bridge (2011)", "2011-09-21", (4, 1, "Episode One", "2018-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(folder: "{0} ({1})", season: "Season {1} ({2})"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "The Bridge"));

            Assert.Equal(
                ["The Bridge (2011)", @"The Bridge (2011)\Season 04 (2018)", @"The Bridge (2011)\Season 04 (2018)\The Bridge (2011) - 04x01 - Episode One.mkv"],
                [.. lib.Tree().Where(p => !p.EndsWith(".nfo", StringComparison.Ordinal))]);
        }

        [Fact]
        public async Task SeasonFolderAndFilePadding_AreIndependent()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\Some.Show.S01E01.mkv");
            TVShowXML show = ScoutHarness.Show("7", "Some Show", "2010-01-01", (1, 1, "Pilot", "2010-01-01"));
            TVScoutOptions options = ScoutHarness.TvOptions(o =>
            {
                o.SeasonNameFormat = "Season {1}";
                o.TVFileNameFormat = "{0} - S{1}E{3} - {2}";
                o.SeasonFolderNumZeroPadding = 0;
                o.SeasonNumZeroPadding = 2;
            });
            TVScout scout = lib.CreateTvScout(options, show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));

            Assert.Equal(
                [@"Some Show\Season 1", @"Some Show\Season 1\Some Show - S01E01 - Pilot.mkv"],
                [.. lib.Tree().Where(p => p.StartsWith(@"Some Show\Season", StringComparison.Ordinal) && !p.EndsWith(".nfo", StringComparison.Ordinal))]);
        }

        [Fact]
        public async Task Storyville_SeasonNumberedByYear_DoesNotRepeatTheYear()
        {
            using ScoutHarness lib = new();
            lib.File(@"Storyville\Season 2023\Storyville.S2023E01.mkv");
            TVShowXML show = ScoutHarness.Show("88", "Storyville", "2003-01-01", (2023, 1, "A Film", "2023-03-01"));
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1} ({2})"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Storyville"));

            Assert.Equal(["Season 2023"], lib.Directories("Storyville"));
        }

        [Fact]
        public async Task Override_AppliesToItsOwnShowOnly_AndDoesNotLeakToTheNextShowInTheBatch()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show A\Season 1\A.S01E01.mkv");
            lib.File(@"Show B\Season 1\B.S01E01.mkv");
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Show A"), new TitleOverrides { MatchedId = "1", SeasonNameFormat = "Series {1}" });
            TVShowXML showA = ScoutHarness.Show("1", "Show A", "2010-01-01", (1, 1, "One", "2010-01-01"));
            TVShowXML showB = ScoutHarness.Show("2", "Show B", "2011-01-01", (1, 1, "One", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1}"), showA);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show A"));
            scout.TVShowXML = showB;
            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show B"));

            Assert.Equal(["Series 01"], lib.Directories("Show A"));
            Assert.Equal(["Season 01"], lib.Directories("Show B"));
        }

        [Fact]
        public async Task Override_IgnoredWhenTheFolderIsMatchedToADifferentSeries()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            string sidecar = TitleOverridesStore.GetPath(Path.Combine(lib.Root, "Some Show"));
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Some Show"), new TitleOverrides { MatchedId = "ORIGINAL", TitleAtSave = "Original Show", SeasonNameFormat = "Series {1}" });
            string before = File.ReadAllText(sidecar);
            TVShowXML other = ScoutHarness.Show("DIFFERENT", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1}"), other);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));

            Assert.Equal(["Season 01"], lib.Directories("Some Show"));
            Assert.Equal(before, File.ReadAllText(sidecar));
            Assert.Contains(lib.LogText, t => t.Contains("Naming overrides ignored", StringComparison.Ordinal) && t.Contains("Original Show", StringComparison.Ordinal));
        }

        [Fact]
        public async Task Override_BringsBackWhenRematchedToTheOriginalSeries()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Some Show"), new TitleOverrides { MatchedId = "ORIGINAL", SeasonNameFormat = "Series {1}" });
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1}"), ScoutHarness.Show("DIFFERENT", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01")));

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));
            Assert.Equal(["Season 01"], lib.Directories("Some Show"));

            scout.TVShowXML = ScoutHarness.Show("ORIGINAL", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01"));
            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));

            Assert.Equal(["Series 01"], lib.Directories("Some Show"));
        }

        [Fact]
        public async Task SeasonOverride_LeavesSpecialsAlone_AndSpecialsOverrideLeavesSeasonsAlone()
        {
            using ScoutHarness lib = new();
            lib.File(@"One\Season 1\O.S01E01.mkv");
            lib.File(@"One\Specials\O.S00E01.mkv");
            lib.File(@"Two\Season 1\T.S01E01.mkv");
            lib.File(@"Two\Specials\T.S00E01.mkv");
            TitleOverridesStore.Save(Path.Combine(lib.Root, "One"), new TitleOverrides { MatchedId = "1", SeasonNameFormat = "Series {1}" });
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Two"), new TitleOverrides { MatchedId = "2", SpecialNameFormat = "Special Features" });
            TVShowXML one = ScoutHarness.Show("1", "One", "2010-01-01", (1, 1, "E", "2010-01-01"), (0, 1, "S", "2010-01-01"));
            TVShowXML two = ScoutHarness.Show("2", "Two", "2010-01-01", (1, 1, "E", "2010-01-01"), (0, 1, "S", "2010-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(), one);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "One"));
            scout.TVShowXML = two;
            await scout.ProcessDirectory(Path.Combine(lib.Root, "Two"));

            Assert.Equal(["Series 01", "Specials"], lib.Directories("One"));
            Assert.Equal(["Season 01", "Special Features"], lib.Directories("Two"));
        }

        [Fact]
        public async Task MalformedOverrideFile_FallsBackToGlobalFormats_WithoutFailing()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            lib.File(@"Some Show\" + TitleOverridesStore.FileName, "{ this is not json");
            TVScout scout = lib.CreateTvScout(Formats(), ScoutHarness.Show("5", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01")));

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));

            Assert.Equal(["Season 01"], lib.Directories("Some Show"));
            Assert.Equal("{ this is not json", File.ReadAllText(Path.Combine(lib.Root, "Some Show", TitleOverridesStore.FileName)));
        }

        [Fact]
        public async Task RenamingIntoAnExistingFolder_KeepsTheDestinationsOverrides_AndTheSourcesAsPrevious()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            lib.File(@"Some Show (2010)\Season 02\S.S02E01.mkv");
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Some Show"), new TitleOverrides { MatchedId = "5", SeasonNameFormat = "Season {1}", TitleAtSave = "from-source" });
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Some Show (2010)"), new TitleOverrides { MatchedId = "5", SeasonNameFormat = "Season {1}", TitleAtSave = "from-destination" });
            TVShowXML show = ScoutHarness.Show("5", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01"), (2, 1, "Two", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(folder: "{0} ({1})"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Some Show"));

            string merged = Path.Combine(lib.Root, "Some Show (2010)");
            Assert.Contains("from-destination", File.ReadAllText(Path.Combine(merged, TitleOverridesStore.FileName)));
            Assert.Contains("from-source", File.ReadAllText(Path.Combine(merged, TitleOverridesStore.FileName + ".previous")));
            Assert.Equal(["Some Show (2010)"], lib.Directories());
            Assert.Equal(["Season 01", "Season 02"], lib.Directories("Some Show (2010)"));
        }

        [Fact]
        public async Task Movie_TitleAlreadyHasItsYear_FolderKeepsOneYear()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat\Heat.1995.mkv");
            MovieXML movie = new() { ID = "949", Title = "Heat (1995)", Year = "1995" };
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), movie);

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat"));

            Assert.Equal(["Heat (1995)"], lib.Directories());
        }

        [Fact]
        public async Task Movie_InGenreFolder_IsRenamedInPlace()
        {
            using ScoutHarness lib = new();
            lib.File(@"Action\Heat\Heat.1995.mkv");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Action", "Heat"));

            Assert.Equal(["Action"], lib.Directories());
            Assert.Equal(["Heat (1995)"], lib.Directories("Action"));
        }

        [Fact]
        public async Task Movie_OverrideAppliesOnlyWhileMatchedToTheSameMovie()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat\Heat.1995.mkv");
            lib.File(@"Alien\Alien.1979.mkv");
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Heat"), new TitleOverrides { MatchedId = "949", MovieFolderNameFormat = "{0} - Director's Cut" });
            TitleOverridesStore.Save(Path.Combine(lib.Root, "Alien"), new TitleOverrides { MatchedId = "OLD", MovieFolderNameFormat = "{0} - Director's Cut" });
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat"));
            scout.MovieXML = new MovieXML { ID = "348", Title = "Alien", Year = "1979" };
            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Alien"));

            Assert.Equal(["Alien (1979)", "Heat - Director's Cut"], lib.Directories());
        }

        // Process All twice must be a no-op the second time: nothing renamed back and forth, no duplicates, nothing lost.
        [Fact]
        public async Task ProcessingTwice_IsIdempotent_WithYearsInEveryFormat()
        {
            using ScoutHarness lib = new();
            lib.File(@"Storyville\Season 2023\Storyville.S2023E01.mkv", "a");
            lib.File(@"Storyville\Specials\Storyville.S00E01.mkv", "b");
            TVShowXML show = ScoutHarness.Show("88", "Storyville (2003)", "2003-01-01", (2023, 1, "A Film (2023)", "2023-03-01"), (0, 1, "Behind The Scenes", "2005-05-01"), (0, 2, "More", "2023-05-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(o =>
            {
                o.TVFolderNameFormat = "{0} ({1})";
                o.SeasonNameFormat = "Season {1} ({2})";
                o.SpecialNameFormat = "Specials ({2}-{3})";
                o.TVFileNameFormat = "{0} - {1}x{3} - {2} ({9})";
            }), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Storyville"));
            string[] first = lib.Tree();
            string firstTop = lib.Directories().Single();
            await scout.ProcessDirectory(Path.Combine(lib.Root, firstTop));

            Assert.Equal(first, lib.Tree());
            Assert.Equal("Storyville (2003)", firstTop);
            Assert.Equal(["Season 2023", "Specials (2005-2023)"], lib.Directories(firstTop));

            Assert.Contains(first, p => p.EndsWith(@"Season 2023\Storyville (2003) - 2023x01 - A Film (2023).mkv", StringComparison.Ordinal));
        }

        // A Specials folder named under an earlier Special Format is still recognised, and renamed to the current format.
        [Fact]
        public async Task SpecialsFolderFromAnEarlierFormat_IsRenamedToTheCurrentOne()
        {
            using ScoutHarness lib = new();
            lib.File(@"Green Wing\Season 1\Green.Wing.S01E01.mkv", "a");
            lib.File(@"Green Wing\Green Wing - Specials\Green.Wing.S00E01.mkv", "b");
            TVShowXML show = ScoutHarness.Show("77", "Green Wing", "2004-09-03", (1, 1, "Pilot", "2004-09-03"), (0, 1, "Christmas Special", "2006-12-28"));
            TVScout scout = lib.CreateTvScout(Formats(season: "{0} ({2}) - Season {1}", special: "{0} ({2}) - Specials"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Green Wing"));

            Assert.Equal(["Green Wing (2004) - Season 01", "Green Wing (2006) - Specials"], lib.Directories("Green Wing"));
        }

        [Fact]
        public async Task EpisodeFileName_TitleAndFormatBothCarryTheYear_ShowsItOnce()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01.mkv");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot (2011)", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(o => o.TVFileNameFormat = "{0} - {1}x{3} - {2} ({9})"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(["Show - 01x01 - Pilot (2011).mkv"], lib.Files(@"Show\Season 01").Where(f => f.EndsWith(".mkv", StringComparison.Ordinal)));
        }

        [Fact]
        public async Task EpisodeFileName_ThatDiffersOnlyByCapitals_IsRenamedToTheFormatsCapitals()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 01\show - 01x01 - pilot.mkv");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(o => o.TVFileNameFormat = "{0} - {1}x{3} - {2}"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(["Show - 01x01 - Pilot.mkv"], lib.Files(@"Show\Season 01").Where(f => f.EndsWith(".mkv", StringComparison.Ordinal)));
        }

        // The entry points below ProcessDirectory (a season or an episode on its own) must apply the same overrides.
        [Fact]
        public async Task ProcessSeasonDirectory_OnItsOwn_AppliesTheTitlesOverride()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            string showFolder = Path.Combine(lib.Root, "Some Show");
            TitleOverridesStore.Save(showFolder, new TitleOverrides { MatchedId = "5", SeasonNameFormat = "Series {1}" });
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1}"), ScoutHarness.Show("5", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01")));

            await scout.ProcessSeasonDirectory(showFolder, new DirectoryInfo(Path.Combine(showFolder, "Season 1")));

            Assert.Equal(["Series 01"], lib.Directories("Some Show"));
        }

        [Fact]
        public async Task ProcessSeasonDirectory_OnItsOwn_IgnoresAnOverrideSavedForAnotherMatch()
        {
            using ScoutHarness lib = new();
            lib.File(@"Some Show\Season 1\S.S01E01.mkv");
            string showFolder = Path.Combine(lib.Root, "Some Show");
            TitleOverridesStore.Save(showFolder, new TitleOverrides { MatchedId = "OTHER", SeasonNameFormat = "Series {1}" });
            TVScout scout = lib.CreateTvScout(Formats(season: "Season {1}"), ScoutHarness.Show("5", "Some Show", "2010-01-01", (1, 1, "One", "2010-01-01")));

            await scout.ProcessSeasonDirectory(showFolder, new DirectoryInfo(Path.Combine(showFolder, "Season 1")));

            Assert.Equal(["Season 01"], lib.Directories("Some Show"));
        }

        // A library-sized run: doubled years, overrides, ignored overrides and plain shows mixed, one scout reused.
        [Fact]
        public async Task ProcessAll_MixedLibrary_NamesEveryShowAndLosesNoFile()
        {
            using ScoutHarness lib = new();
            const int shows = 30;
            for (int i = 0; i < shows; i++)
            {
                lib.File($@"Show {i}\Season 1\Show.{i}.S01E01.mkv", $"content-{i}-a");
                lib.File($@"Show {i}\Season 1\Show.{i}.S01E02.mkv", $"content-{i}-b");
                if (i % 3 == 0)
                {
                    TitleOverridesStore.Save(Path.Combine(lib.Root, $"Show {i}"), new TitleOverrides { MatchedId = i.ToString(), SeasonNameFormat = "Series {1}" });
                }
                else if (i % 3 == 1)
                {
                    TitleOverridesStore.Save(Path.Combine(lib.Root, $"Show {i}"), new TitleOverrides { MatchedId = "STALE", SeasonNameFormat = "Series {1}" });
                }
            }

            string[] before = [.. Directory.GetFiles(lib.Root, "*.mkv", SearchOption.AllDirectories).Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
            TVScout scout = lib.CreateTvScout(Formats(folder: "{0} ({1})", season: "Season {1} ({2})"), ScoutHarness.Show("0", "Show 0 (2010)", "2010-01-01", (1, 1, "A", "2010-01-01"), (1, 2, "B", "2010-01-02")));
            for (int i = 0; i < shows; i++)
            {
                // Alternate titles that already carry their year with ones that do not.
                string title = i % 2 == 0 ? $"Show {i} (2010)" : $"Show {i}";
                scout.TVShowXML = ScoutHarness.Show(i.ToString(), title, "2010-01-01", (1, 1, "A", "2010-01-01"), (1, 2, "B", "2010-01-02"));
                await scout.ProcessDirectory(Path.Combine(lib.Root, $"Show {i}"));
            }

            string[] after = [.. Directory.GetFiles(lib.Root, "*.mkv", SearchOption.AllDirectories).Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
            Assert.Equal(before, after);
            Assert.Equal(shows, lib.Directories().Length);
            Assert.DoesNotContain(lib.Directories(), d => d.Contains("(2010) (2010)", StringComparison.Ordinal));
            // Show 0 has an active override ("Series 01"), show 1 a stale one (global "Season 01 (2010)"), show 2 none.
            Assert.Equal(["Series 01"], lib.Directories("Show 0 (2010)"));
            Assert.Equal(["Season 01 (2010)"], lib.Directories(lib.Directories().Single(d => d.StartsWith("Show 1 ", StringComparison.Ordinal))));
            Assert.Equal(["Season 01 (2010)"], lib.Directories(lib.Directories().Single(d => d.StartsWith("Show 2 ", StringComparison.Ordinal))));
        }

        // Golden rule: two different files that map to the same name must never overwrite one another.
        [Fact]
        public async Task TwoFilesForTheSameEpisode_NeitherIsOverwritten()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01.mkv", "first-copy");
            lib.File(@"Show\Season 1\Show.1x01.720p.mkv", "second-copy");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            string[] contents = [.. Directory.GetFiles(lib.Root, "*.mkv", SearchOption.AllDirectories).Select(File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
            Assert.Equal(["first-copy", "second-copy"], contents);
        }

        // Two files for one episode: the second keeps a numbered name. Processing the folder again must leave both alone; before
        // the fix the numbered file was moved to the next free number and back on every pass and Process All never finished.
        [Fact]
        public async Task TwoFilesForOneEpisode_AreKeptWithANumberedName_AndProcessingAgainIsStable()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01.mkv", "first");
            lib.File(@"Show\Season 1\Show.S01E01.720p.mkv", "second");
            TVShowXML show = ScoutHarness.Show("1", "Show", "2020-01-01", (1, 1, "Pilot", "2020-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(), show);

            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));
            string[] afterFirst = lib.Tree();
            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));

            Assert.Equal(afterFirst, lib.Tree());
            string[] videos = [.. lib.Tree().Where(p => p.EndsWith(".mkv", StringComparison.Ordinal))];
            Assert.Equal(2, videos.Length);
            Assert.Equal(["first", "second"], [.. videos.Select(v => System.IO.File.ReadAllText(Path.Combine(lib.Root, v))).OrderBy(c => c, StringComparer.Ordinal)]);
        }

        [Fact]
        public async Task TwoVideosForOneMovie_AreKeptWithANumberedName_AndProcessingAgainIsStable()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat\Heat.1995.mkv", "first");
            lib.File(@"Heat\Heat.1995.720p.mkv", "second");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await FinishesWithin(() => scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat")));
            string folder = Path.Combine(lib.Root, lib.Directories().Single());
            string[] afterFirst = [.. Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal)];
            await FinishesWithin(() => scout.ProcessMovieDirectory(folder));

            string[] afterSecond = [.. Directory.GetFiles(folder).Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal)];
            Assert.Equal(afterFirst, afterSecond);
            string[] videos = [.. Directory.GetFiles(folder, "*.mkv").Select(System.IO.File.ReadAllText).OrderBy(c => c, StringComparer.Ordinal)];
            Assert.Equal(["first", "second"], videos);
        }

        // Split files: Kodi, Plex, Jellyfin and Emby all stack "Name - cd1", "disc2", "part3", "pt1", so a rename must keep the token
        // instead of giving both parts one name (which left "Name" and "Name #2").
        [Theory]
        [InlineData("Heat.cd1.mkv", "Heat.cd2.mkv", "Heat - CD1.mkv", "Heat - CD2.mkv")]
        [InlineData("Heat - part1.mkv", "Heat - part2.mkv", "Heat - part1.mkv", "Heat - part2.mkv")]
        [InlineData("Heat (1995) - pt1.mkv", "Heat (1995) - pt2.mkv", "Heat - pt1.mkv", "Heat - pt2.mkv")]
        [InlineData("Heat.disc1.mkv", "Heat.disc2.mkv", "Heat - disc1.mkv", "Heat - disc2.mkv")]
        [InlineData("Heat dvd 1.avi", "Heat dvd 2.avi", "Heat - dvd 1.avi", "Heat - dvd 2.avi")]
        public async Task Movie_SplitFiles_KeepTheirPartToken_AndProcessingAgainIsStable(string first, string second, string expectedFirst, string expectedSecond)
        {
            using ScoutHarness lib = new();
            lib.File(Path.Combine("Heat", first), "first");
            lib.File(Path.Combine("Heat", second), "second");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await FinishesWithin(() => scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat")));
            string folder = Path.Combine(lib.Root, lib.Directories().Single());
            string[] afterFirst = VideoNames(folder);
            await FinishesWithin(() => scout.ProcessMovieDirectory(folder));

            Assert.Equal(afterFirst, VideoNames(folder));
            Assert.Equal([expectedFirst, expectedSecond], afterFirst);
            Assert.Equal(["first", "second"], [.. afterFirst.Select(v => System.IO.File.ReadAllText(Path.Combine(folder, v)))]);
        }

        // A title that ends in "Part 2" is a title, not a split file: with no sibling part it is renamed like any other movie.
        [Fact]
        public async Task Movie_ATitleEndingInPart2_IsNotTreatedAsASplitFile()
        {
            using ScoutHarness lib = new();
            lib.File(@"Deathly Hallows\Deathly Hallows - Part 2.mkv", "film");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "12445", Title = "Deathly Hallows - Part 2", Year = "2011" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Deathly Hallows"));

            Assert.Equal(["Deathly Hallows - Part 2.mkv"], VideoNames(Path.Combine(lib.Root, "Deathly Hallows - Part 2 (2011)")));
        }

        [Fact]
        public async Task Episode_SplitFiles_KeepTheirPartToken_AndProcessingAgainIsStable()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show - s01e01 - pt1.avi", "first");
            lib.File(@"Show\Season 1\Show - s01e01 - pt2.avi", "second");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(), show);

            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));
            string season = Path.Combine(lib.Root, "Show", "Season 01");
            string[] afterFirst = VideoNames(season);
            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));

            Assert.Equal(afterFirst, VideoNames(season));
            Assert.Equal(["Show - 01x01 - Pilot - pt1.avi", "Show - 01x01 - Pilot - pt2.avi"], afterFirst);
            Assert.Equal(["first", "second"], [.. afterFirst.Select(v => System.IO.File.ReadAllText(Path.Combine(season, v)))]);
        }

        // A suffix extra (-featurette, -deleted ...) sits beside the film and is not the film: before, it was renamed to the film's name
        // and the film itself became "#2".
        [Fact]
        public async Task Movie_SuffixExtra_IsLeftAlone_WhileTheFilmIsRenamed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\Heat.1995.mkv", "film");
            lib.File(@"Heat (1995)\Heat (1995)-featurette.mkv", "bonus");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await FinishesWithin(() => scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat (1995)")));

            string folder = Path.Combine(lib.Root, "Heat (1995)");
            Assert.Equal(["Heat (1995)-featurette.mkv", "Heat.mkv"], VideoNames(folder));
            Assert.Equal("bonus", System.IO.File.ReadAllText(Path.Combine(folder, "Heat (1995)-featurette.mkv")));
            Assert.Equal("film", System.IO.File.ReadAllText(Path.Combine(folder, "Heat.mkv")));
        }

        // A title that contains the word "trailer" is a film: it must not gain a " - Trailer" suffix.
        [Fact]
        public async Task Movie_TitleWithTheWordTrailer_IsNotATrailer()
        {
            using ScoutHarness lib = new();
            lib.File(@"Trailer Park Boys (2006)\Trailer Park Boys (2006).mkv", "film");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "1", Title = "Trailer Park Boys", Year = "2006" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Trailer Park Boys (2006)"));

            Assert.Equal(["Trailer Park Boys.mkv"], VideoNames(Path.Combine(lib.Root, "Trailer Park Boys (2006)")));
        }

        [Fact]
        public async Task Episode_SuffixExtra_IsLeftAlone_WhileTheEpisodeIsRenamed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01.mkv", "episode");
            lib.File(@"Show\Season 1\Show.S01E01-featurette.mkv", "bonus");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot", "2011-01-01"));
            TVScout scout = lib.CreateTvScout(Formats(), show);

            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));

            string season = Path.Combine(lib.Root, "Show", "Season 01");
            Assert.Equal(["Show - 01x01 - Pilot.mkv", "Show.S01E01-featurette.mkv"], VideoNames(season));
            Assert.Equal("bonus", System.IO.File.ReadAllText(Path.Combine(season, "Show.S01E01-featurette.mkv")));
        }

        // Versions and editions: two cuts of one film in one folder keep the label that tells them apart (Jellyfin and Emby: " - label"
        // after the name; Plex: "{edition-label}"), instead of both wanting one name and leaving "Name" and "Name #2".
        [Theory]
        [InlineData("{0}", "Blade Runner.mkv", "Blade Runner - Final Cut.mkv")]
        [InlineData("{0} ({1})", "Blade Runner (1982).mkv", "Blade Runner (1982) - Final Cut.mkv")]
        public async Task Movie_VersionLabel_IsKept_AndProcessingAgainIsStable(string fileFormat, string expectedPlain, string expectedVersion)
        {
            using ScoutHarness lib = new();
            lib.File(@"Blade Runner (1982)\Blade Runner (1982).mkv", "theatrical");
            lib.File(@"Blade Runner (1982)\Blade Runner (1982) - Final Cut.mkv", "final");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(o => o.MovieFileNameFormat = fileFormat), new MovieXML { ID = "78", Title = "Blade Runner", Year = "1982" });
            string folder = Path.Combine(lib.Root, "Blade Runner (1982)");

            await FinishesWithin(() => scout.ProcessMovieDirectory(folder));
            string[] afterFirst = VideoNames(folder);
            await FinishesWithin(() => scout.ProcessMovieDirectory(folder));

            Assert.Equal(afterFirst, VideoNames(folder));
            Assert.Equal([expectedVersion, expectedPlain], afterFirst);
            Assert.Equal("theatrical", System.IO.File.ReadAllText(Path.Combine(folder, expectedPlain)));
            Assert.Equal("final", System.IO.File.ReadAllText(Path.Combine(folder, expectedVersion)));
        }

        [Fact]
        public async Task Movie_PlexEditionTagOnAFile_IsKept()
        {
            using ScoutHarness lib = new();
            lib.File(@"Blade Runner (1982)\Blade Runner (1982).mkv", "theatrical");
            lib.File(@"Blade Runner (1982)\Blade Runner (1982) {edition-Director's Cut}.mkv", "directors");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "78", Title = "Blade Runner", Year = "1982" });
            string folder = Path.Combine(lib.Root, "Blade Runner (1982)");

            await FinishesWithin(() => scout.ProcessMovieDirectory(folder));

            Assert.Equal(["Blade Runner {edition-Director's Cut}.mkv", "Blade Runner.mkv"], VideoNames(folder));
            Assert.Equal("directors", System.IO.File.ReadAllText(Path.Combine(folder, "Blade Runner {edition-Director's Cut}.mkv")));
        }

        // Plex's own layout: one folder per edition. The folders must stay apart, not be merged into one.
        [Fact]
        public async Task Movie_PlexEditionFolders_StayInTheirOwnFolders()
        {
            using ScoutHarness lib = new();
            lib.File(@"Blade Runner (1982)\Blade Runner (1982).mkv", "theatrical");
            lib.File(@"Blade Runner (1982) {edition-Final Cut}\Blade Runner (1982) {edition-Final Cut}.mkv", "final");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(o => o.MovieFileNameFormat = "{0} ({1})"), new MovieXML { ID = "78", Title = "Blade Runner", Year = "1982" });

            await FinishesWithin(() => scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Blade Runner (1982)")));
            await FinishesWithin(() => scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Blade Runner (1982) {edition-Final Cut}")));

            Assert.Equal(["Blade Runner (1982)", "Blade Runner (1982) {edition-Final Cut}"], lib.Directories());
            Assert.Equal(["Blade Runner (1982).mkv"], VideoNames(Path.Combine(lib.Root, "Blade Runner (1982)")));
            Assert.Equal(["Blade Runner (1982) {edition-Final Cut}.mkv"], VideoNames(Path.Combine(lib.Root, "Blade Runner (1982) {edition-Final Cut}")));
        }

        // Only the two documented shapes are labels: a scene release name is still cleaned up exactly as before.
        [Fact]
        public async Task Movie_ReleaseTagsAreNotMistakenForALabel()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\Heat.1995.1080p.BluRay.x264-GRP.mkv", "film");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Heat (1995)"));

            Assert.Equal(["Heat.mkv"], VideoNames(Path.Combine(lib.Root, "Heat (1995)")));
        }

        [Fact]
        public async Task Episode_VersionLabels_AreKept_AndProcessingAgainIsStable()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show - s01e01 - 1080p.mkv", "hd");
            lib.File(@"Show\Season 1\Show - s01e01 - 4K.mkv", "uhd");
            lib.File(@"Show\Season 1\Show - S01E02 - Second.mkv", "plain");
            lib.File(@"Show\Season 1\Show - S01E02 - Second - Original.mkv", "original");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2011-01-01", (1, 1, "Pilot", "2011-01-01"), (1, 2, "Second", "2011-01-08"));
            TVScout scout = lib.CreateTvScout(Formats(), show);
            string season = Path.Combine(lib.Root, "Show", "Season 01");

            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));
            string[] afterFirst = VideoNames(season);
            await FinishesWithin(() => scout.ProcessDirectory(Path.Combine(lib.Root, "Show")));

            Assert.Equal(afterFirst, VideoNames(season));
            Assert.Equal(
                ["Show - 01x01 - Pilot - 1080p.mkv", "Show - 01x01 - Pilot - 4K.mkv", "Show - 01x02 - Second - Original.mkv", "Show - 01x02 - Second.mkv"],
                afterFirst);
            Assert.Equal("uhd", System.IO.File.ReadAllText(Path.Combine(season, "Show - 01x01 - Pilot - 4K.mkv")));
            Assert.Equal("original", System.IO.File.ReadAllText(Path.Combine(season, "Show - 01x02 - Second - Original.mkv")));
        }

        // The video files directly in a folder, by name.
        private static string[] VideoNames(string folder) =>
            [.. Directory.GetFiles(folder).Where(f => new[] { ".mkv", ".mp4", ".avi" }.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal)];

        // Runs on a worker thread so a scout that spins forever fails the test instead of hanging the run.
        private static async Task FinishesWithin(Func<Task> work)
        {
            Task run = Task.Run(work);
            Task finished = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(20)));
            Assert.True(ReferenceEquals(finished, run), "processing did not finish within 20 seconds");
            await run;
        }
    }
}
