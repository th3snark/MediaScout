using System.IO;
using MediaScout.Helpers;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // A label the user already put in a name (" - Final Cut", "{edition-Final Cut}") is kept; release tags and look-alikes are not mistaken for one.
    public class VersionLabelsTests
    {
        [Theory]
        [InlineData("Blade Runner (1982) {edition-Director's Cut}", "{edition-Director's Cut}")]
        [InlineData("Blade Runner {EDITION-Final Cut}", "{EDITION-Final Cut}")]
        [InlineData("Blade Runner (1982)", null)]
        [InlineData("Blade Runner {edition-}", null)]
        public void TheEditionTag_IsFoundWhereverItSits(string name, string? expected) =>
            Assert.Equal(expected, VersionLabels.FindEditionTag(name));

        [Theory]
        [InlineData("Blade Runner (1982) - Final Cut", " - Final Cut")]
        [InlineData("Blade Runner (1982) - 2160p", " - 2160p")]
        [InlineData("Blade Runner (1982) {edition-Final Cut}", " {edition-Final Cut}")]
        [InlineData("Blade Runner (1982)", null)]
        [InlineData("Blade Runner (1982) - ", null)]
        [InlineData("Blade Runner (1982) Final Cut", null)]
        [InlineData("Blade.Runner.1982.1080p.BluRay.x264-GRP", null)]
        [InlineData("Alien - Final Cut", null)]
        public void AMovieFilesLabel_IsWhatFollowsItsKnownName(string baseName, string? expected) =>
            Assert.Equal(expected, VersionLabels.FindMovieFileLabel(baseName, ["Blade Runner (1982)", "Blade Runner"]));

        [Fact]
        public void ATitleThatContainsADash_IsNotALabel()
        {
            // "Heat - Part Two" is the whole title here; only the longest known name that matches decides.
            Assert.Null(VersionLabels.FindMovieFileLabel("Heat - Part Two", ["Heat", "Heat - Part Two"]));
            Assert.Equal(" - 4K", VersionLabels.FindMovieFileLabel("Heat - Part Two - 4K", ["Heat", "Heat - Part Two"]));
        }

        [Fact]
        public void NoKnownNames_MeansNoLabel() =>
            Assert.Null(VersionLabels.FindMovieFileLabel("Heat - 4K", [null, "", " "]));

        private static string? EpisodeLabel(ScoutHarness lib, string fileName, bool differingTails, params string[] others)
        {
            foreach (string other in others)
            {
                lib.File(Path.Combine("Show", other));
            }

            string path = lib.File(Path.Combine("Show", fileName));
            return VersionLabels.ForEpisodeFile(new FileInfo(path), [".mkv"], differingTails);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void AnEpisodeWithAnExtraTail_KeepsItsLabel_AndThePlainOneHasNone(bool differingTails)
        {
            using ScoutHarness lib = new();
            Assert.Equal(" - 4K", EpisodeLabel(lib, "Show - S01E01 - Pilot - 4K.mkv", differingTails, "Show - S01E01 - Pilot.mkv"));
            Assert.Null(VersionLabels.ForEpisodeFile(new FileInfo(Path.Combine(lib.Root, "Show", "Show - S01E01 - Pilot.mkv")), [".mkv"], differingTails));
        }

        [Fact]
        public void TwoEpisodesThatDifferAfterASharedDash_KeepTheirOwnTails_OnlyWhenAsked()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Show - s01e01 - 1080p.mkv");
            lib.File(@"Show\Show - s01e01 - 4K.mkv");
            FileInfo first = new(Path.Combine(lib.Root, "Show", "Show - s01e01 - 1080p.mkv"));
            FileInfo second = new(Path.Combine(lib.Root, "Show", "Show - s01e01 - 4K.mkv"));

            Assert.Equal(" - 1080p", VersionLabels.ForEpisodeFile(first, [".mkv"], allowDifferingTails: true));
            Assert.Equal(" - 4K", VersionLabels.ForEpisodeFile(second, [".mkv"], allowDifferingTails: true));
            Assert.Null(VersionLabels.ForEpisodeFile(first, [".mkv"], allowDifferingTails: false));
        }

        [Fact]
        public void TheSameEpisodeInTwoNamingStyles_IsADuplicate_NotAVersion()
        {
            using ScoutHarness lib = new();
            Assert.Null(EpisodeLabel(lib, "Show - S01E01 - Pilot.mkv", differingTails: true, "Show - 1x01 - Pilot.mkv"));
        }

        [Fact]
        public void ADottedReleaseTag_IsNotALabel()
        {
            using ScoutHarness lib = new();
            Assert.Null(EpisodeLabel(lib, "Show.S01E01.720p.mkv", differingTails: true, "Show.S01E01.mkv"));
        }

        [Fact]
        public void TwoDifferentEpisodes_AreNotVersionsOfEachOther()
        {
            using ScoutHarness lib = new();
            Assert.Null(EpisodeLabel(lib, "Show - S01E01 - 4K.mkv", differingTails: true, "Show - S01E02 - 4K.mkv"));
        }
    }
}
