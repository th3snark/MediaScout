using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using MediaScout.Extensions;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // A video file that holds several episodes: read every episode from its name, name it with the range, and write one .nfo
    // with a block per episode, as Kodi, Plex, Jellyfin and Emby document.
    public class MultiEpisodeTests
    {
        [Theory]
        [InlineData("Show S01E01E02.mkv", new[] { 1, 2 })]
        [InlineData("Show S01E01E02E04.mkv", new[] { 1, 2, 4 })]
        [InlineData("Show S01E01-E03.mkv", new[] { 1, 2, 3 })]
        [InlineData("Show s01e01-e02.mkv", new[] { 1, 2 })]
        [InlineData("Show S01E01-S01E03.mkv", new[] { 1, 2, 3 })]
        [InlineData("Show - s01e01 - s01e02.mkv", new[] { 1, 2 })]
        [InlineData("Show s01e01-03.mkv", new[] { 1, 2, 3 })]
        [InlineData("Show 1x01x02.mkv", new[] { 1, 2 })]
        [InlineData("Show 1x01-1x03.mkv", new[] { 1, 2, 3 })]
        [InlineData("Show - 01x01-01x02 - Pilot + Second.mkv", new[] { 1, 2 })]
        [InlineData("Show 1x01-03.mkv", new[] { 1, 2, 3 })]
        public void SeveralEpisodesInAName_AreAllRead(string fileName, int[] expected)
        {
            Assert.True(FileNameHelper.TryParseTVFileName(fileName, out int season, out int episode));
            Assert.Equal(expected, FileNameHelper.EpisodeNumbers(fileName, season, episode));
        }

        [Theory]
        [InlineData("Show S01E01.mkv")]
        [InlineData("Show - 01x01 - 24 Hours.mkv")]          // a title that starts with a number is not a range
        [InlineData("Show S01E01 - E3 Conference.mkv")]      // nor one that starts with "E" and a number
        [InlineData("Show S01E01-720p.mkv")]                 // a quality tag is not an episode
        [InlineData("Show S01E01-1080p.mkv")]
        [InlineData("Show S01E05-E02.mkv")]                  // a range that runs backwards
        [InlineData("Show S01E01-S02E01.mkv")]               // a run into the next season is not followed
        [InlineData("Show S01E01-E99.mkv")]                  // nor an implausibly long one
        public void ANameWithOneEpisode_GivesJustThatOne(string fileName)
        {
            Assert.True(FileNameHelper.TryParseTVFileName(fileName, out int season, out int episode));
            Assert.Equal([episode], FileNameHelper.EpisodeNumbers(fileName, season, episode));
        }

        [Theory]
        [InlineData("{0} - {1}x{3} - {2}", "Show - 01x01-01x02 - Pilot + Second")]
        [InlineData("{0} - S{1}E{3} - {2}", "Show - S01E01-E02 - Pilot + Second")]
        [InlineData("{0} - s{1}e{3}", "Show - s01e01-e02")]
        [InlineData("{0} - {3} - {2}", "Show - 01-02 - Pilot + Second")]
        [InlineData("{0} - {2}", "Show - Pilot + Second")]
        public void TheRange_IsWrittenInTheFormatsOwnStyle(string format, string expected)
        {
            object?[] args = ["Show", "01", "Pilot", "01"];
            (string expandedFormat, object?[] expandedArgs) = NamingFormatter.WithEpisodeRange(format, args, "02", "Pilot + Second");

            Assert.Equal(expected, NamingFormatter.FormatFileName(expandedFormat, expandedArgs, "-"));
        }

        [Fact]
        public void TheNfo_HasABlockPerEpisode_AndReadsBackAsTheFirst()
        {
            using ScoutHarness lib = new();
            EpisodeXML[] episodes =
            [
                new() { ID = "101", EpisodeName = "Pilot", SeasonNumber = "1", EpisodeNumber = "1", FirstAired = "2020-01-01" },
                new() { ID = "102", EpisodeName = "Second", SeasonNumber = "1", EpisodeNumber = "2", FirstAired = "2020-01-08" },
            ];

            episodes.SaveNFO(lib.Root, "Show - 01x01-01x02");
            string path = episodes[0].GetNFOFilePath(lib.Root, "Show - 01x01-01x02");
            string text = File.ReadAllText(path);

            Assert.Equal(1, text.Split("<?xml").Length - 1);
            XElement[] blocks = [.. XElement.Parse("<all>" + text[(text.IndexOf("?>", StringComparison.Ordinal) + 2)..] + "</all>").Elements("episodedetails")];
            Assert.Equal(["1", "2"], blocks.Select(b => b.Element("episode")!.Value));
            Assert.Equal(["Pilot", "Second"], blocks.Select(b => b.Element("title")!.Value));
            Assert.Equal(["101", "102"], blocks.Select(b => b.Element("uniqueid")!.Value));

            // The app reads the first block back, and it is not reported as a broken file.
            EpisodeNFO? loaded = null;
            Assert.True(MetadataFileHelper.TryLoad<EpisodeNFO>(path, nfo => loaded = nfo));
            Assert.Equal("101", loaded!.ID);
            Assert.False(MetadataFileHelper.ExistingMatchDiffers<EpisodeNFO>(path, "101", nfo => nfo.ID));
            Assert.True(MetadataFileHelper.ExistingMatchDiffers<EpisodeNFO>(path, "999", nfo => nfo.ID));
        }

        // The episode editor loads the first block; saving it must not cut the file down to one episode.
        [Fact]
        public void SavingFromTheEditor_KeepsTheOtherEpisodesBlocks()
        {
            using ScoutHarness lib = new();
            EpisodeXML[] episodes =
            [
                new() { ID = "101", EpisodeName = "Pilot", SeasonNumber = "1", EpisodeNumber = "1" },
                new() { ID = "102", EpisodeName = "Second", SeasonNumber = "1", EpisodeNumber = "2" },
            ];
            episodes.SaveNFO(lib.Root, "both");
            string path = episodes[0].GetNFOFilePath(lib.Root, "both");

            EpisodeNFO? first = null;
            Assert.True(MetadataFileHelper.TryLoad<EpisodeNFO>(path, nfo => first = nfo));
            first!.Plot = "Edited.";
            first.SaveKeepingOtherEpisodes(path);

            string text = File.ReadAllText(path);
            Assert.Contains("<plot>Edited.</plot>", text);
            Assert.Contains("<title>Second</title>", text);

            // A single-episode file is saved as it always was.
            EpisodeNFO single = episodes[0].ToNFO();
            string singlePath = Path.Combine(lib.Root, "single.nfo");
            single.SaveKeepingOtherEpisodes(singlePath);
            Assert.DoesNotContain("Second", File.ReadAllText(singlePath));
        }

        [Fact]
        public void OneEpisode_IsWrittenAsBefore()
        {
            using ScoutHarness lib = new();
            EpisodeXML episode = new() { ID = "101", EpisodeName = "Pilot", SeasonNumber = "1", EpisodeNumber = "1" };

            new[] { episode }.SaveNFO(lib.Root, "a");
            episode.SaveNFO(lib.Root, "b");

            Assert.Equal(File.ReadAllText(episode.GetNFOFilePath(lib.Root, "b")), File.ReadAllText(episode.GetNFOFilePath(lib.Root, "a")));
        }

        private static TVShowXML Show() => ScoutHarness.Show("7", "Show", "2020-01-01",
            (1, 1, "Pilot", "2020-01-01"), (1, 2, "Second", "2020-01-08"), (1, 3, "Third", "2020-01-15"));

        private static string[] Videos(string folder) =>
            [.. Directory.GetFiles(folder, "*.mkv").Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.Ordinal)];

        [Theory]
        [InlineData("Show.S01E01E02.mkv", "{0} - {1}x{3} - {2}", "Show - 01x01-01x02 - Pilot + Second.mkv")]
        [InlineData("Show.S01E01-E03.mkv", "{0} - S{1}E{3} - {2}", "Show - S01E01-E03 - Pilot + Second + Third.mkv")]
        public async Task AMultiEpisodeFile_IsNamedWithItsRange_DescribesEveryEpisode_AndProcessingAgainIsStable(string file, string format, string expected)
        {
            using ScoutHarness lib = new();
            lib.File(Path.Combine("Show", "Season 1", file), "both");
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(o => o.TVFileNameFormat = format), Show());
            string season = Path.Combine(lib.Root, "Show", "Season 01");

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));
            string[] afterFirst = [.. lib.Tree()];
            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(afterFirst, lib.Tree());
            Assert.Equal([expected], Videos(season));
            Assert.Equal("both", File.ReadAllText(Path.Combine(season, expected)));
            string nfo = File.ReadAllText(Path.Combine(season, Path.ChangeExtension(expected, ".nfo")));
            Assert.Contains("<title>Pilot</title>", nfo);
            Assert.Contains("<title>Second</title>", nfo);
        }

        [Fact]
        public async Task AnEpisodeTVDBDoesNotHave_IsLeftOutOfTheRange()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E03E04.mkv", "x");
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), Show());

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));

            Assert.Equal(["Show - 01x03 - Third.mkv"], Videos(Path.Combine(lib.Root, "Show", "Season 01")));
            Assert.Contains(lib.LogText, line => line.Contains("not found in Season 1", StringComparison.Ordinal));
        }

        // The episode list shows a multi-episode file as its first episode, read from the first block of its .nfo.
        [Fact]
        public async Task TheEpisodeList_ReadsTheFirstEpisodeOfAMultiEpisodeFile()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01E02.mkv", "x");
            TVScout scout = lib.CreateTvScout(ScoutHarness.TvOptions(), Show());
            await scout.ProcessDirectory(Path.Combine(lib.Root, "Show"));
            string folder = Path.Combine(lib.Root, "Show", "Season 01");

            Season season = new(folder, "Season 01", new TVShow(Path.Combine(lib.Root, "Show"), "Show", false), false);
            Episode episode = season.EpisodeCollection!.Single();
            episode.Load();

            Assert.Equal("Pilot", episode.EpisodeName);
        }
    }
}
