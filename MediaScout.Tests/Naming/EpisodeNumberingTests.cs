using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // Episode names without the usual "S01E02": a daily show named by its air date, and an episode marked only "E05" in a season folder.
    public class EpisodeNumberingTests
    {
        [Theory]
        [InlineData("Colbert 2011-11-15 Elijah Wood.mkv", "2011-11-15")]
        [InlineData("Colbert.2011.11.15.mkv", "2011-11-15")]
        [InlineData("Colbert 2011 11 15.mkv", "2011-11-15")]
        [InlineData("Colbert 15-11-2011.mkv", "2011-11-15")]
        [InlineData("Colbert 15.11.2011.mkv", "2011-11-15")]
        public void AnAirDate_IsRead_YearOrDayFirst(string fileName, string expected)
        {
            Assert.True(FileNameHelper.TryParseAirDate(fileName, out string airDate));
            Assert.Equal(expected, airDate);
        }

        [Theory]
        [InlineData("Show S01E02.mkv")]
        [InlineData("Show 2011-13-45.mkv")] // not a calendar date
        [InlineData("Show (2011).mkv")]
        public void ANameWithoutARealDate_HasNone(string fileName) =>
            Assert.False(FileNameHelper.TryParseAirDate(fileName, out _));

        [Theory]
        [InlineData("Show - E05.mkv", 5)]
        [InlineData("Show ep05.mkv", 5)]
        [InlineData("Show.Ep.12.mkv", 12)]
        [InlineData("Show - Episode 7.mkv", 7)]
        public void AnEpisodeWithOnlyAMarker_IsRead(string fileName, int expected)
        {
            Assert.True(FileNameHelper.TryParseEpisodeOnly(fileName, out int episode));
            Assert.Equal(expected, episode);
        }

        [Theory]
        [InlineData("24 Hours.mkv")]   // a title that starts with a number has no episode marker
        [InlineData("The Episode.mkv")]
        [InlineData("Show - Pilot.mkv")]
        public void ATitleIsNotAnEpisodeMarker(string fileName) =>
            Assert.False(FileNameHelper.TryParseEpisodeOnly(fileName, out _));

        [Fact]
        public void ExplicitSeasonAndEpisode_IsTold()
        {
            Assert.True(FileNameHelper.HasExplicitSeasonEpisode("Show S01E02.mkv"));
            Assert.True(FileNameHelper.HasExplicitSeasonEpisode("Show 1x02.mkv"));
            Assert.False(FileNameHelper.HasExplicitSeasonEpisode("Show 2011.11.15.mkv"));
        }

        private static TVShowXML Daily() => ScoutHarness.Show("71256", "Colbert", "2005-10-17",
            (2011, 145, "Elijah Wood", "2011-11-15"), (2011, 146, "Someone Else", "2011-11-16"), (0, 3, "A Special", "2011-11-15"));

        private static string[] Videos(string folder) =>
            [.. Directory.GetFiles(folder, "*.mkv").Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal)];

        [Fact]
        public async Task ADailyShowsEpisode_IsFoundByItsAirDate_AndMovedAndRenamed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Colbert\Colbert.2011.11.15.mkv", "x");
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), Daily());

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Colbert"));

            // The regular episode of that day wins over the special that aired the same day.
            Assert.Equal(["Colbert - 2011x145 - Elijah Wood.mkv"], Videos(Path.Combine(lib.Root, "Colbert", "Season 2011")));
            Assert.Contains(lib.LogText, line => line.StartsWith("Aired 2011-11-15", StringComparison.Ordinal));
        }

        [Fact]
        public async Task ADateNothingAiredOn_IsLeftAlone()
        {
            using ScoutHarness lib = new();
            lib.File(@"Colbert\Season 2011\Colbert 2011-12-25.mkv", "x");
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), Daily());

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Colbert"));

            Assert.Equal(["Colbert 2011-12-25.mkv"], Videos(Path.Combine(lib.Root, "Colbert", "Season 2011")));
        }

        [Fact]
        public async Task AnEpisodeMarkedOnlyE05_TakesItsSeasonFoldersSeason()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 2\Show - E05.mkv", "x");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2020-01-01", (1, 5, "Wrong One", "2020-01-01"), (2, 5, "Right One", "2021-01-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(["Show - 02x05 - Right One.mkv"], Videos(Path.Combine(lib.Root, "Show", "Season 02")));
        }

        // With Move TV Files off, a show kept without season folders (as Kodi and Emby allow) is processed where it is.
        [Fact]
        public async Task WithMoveOff_EpisodesInTheShowFolder_AreNamedAndDescribedInPlace()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Show.S01E01.mkv", "x");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2020-01-01", (1, 1, "Pilot", "2020-01-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(o => o.MoveTVFiles = false), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            string folder = Path.Combine(lib.Root, "Show");
            Assert.Equal(["Show - 01x01 - Pilot.mkv"], Videos(folder));
            Assert.True(File.Exists(Path.Combine(folder, "Show - 01x01 - Pilot.nfo")));
            Assert.Empty(lib.Directories("Show"));
        }

        [Fact]
        public async Task AnEpisodeMarkedOnlyE05_InTheShowFolder_IsNotGuessed()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Show - E05.mkv", "x");
            TVShowXML show = ScoutHarness.Show("7", "Show", "2020-01-01", (1, 5, "Pilot", "2020-01-01"));
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(["Show - E05.mkv"], Videos(Path.Combine(lib.Root, "Show")));
        }
    }
}
