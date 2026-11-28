using System.Linq;
using System.Threading.Tasks;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The allowed video extensions are matched without regard to capitals everywhere: the lists, the scans and the scouts
    // must agree, or a file called HEAT.MKV is processed by Process All yet never shown in the list.
    public class AllowedFileTypesTests
    {
        [Fact]
        public void Parse_TrimsEntries_AndDropsEmptyOnes()
        {
            Assert.Equal([".mkv", ".mp4", ".avi"], AllowedFileTypes.Parse(" .mkv; .mp4 ;;.avi;"));
            Assert.Empty(AllowedFileTypes.Parse(null));
            Assert.Empty(AllowedFileTypes.Parse(""));
        }

        [Theory]
        [InlineData(".mkv", ".mkv", true)]
        [InlineData(".MKV", ".mkv", true)]
        [InlineData(".mkv", ".MKV", true)]
        [InlineData(".avi", ".mkv", false)]
        public void Contains_IgnoresCapitals(string extension, string allowed, bool expected) =>
            Assert.Equal(expected, AllowedFileTypes.Contains([allowed], extension));

        [Fact]
        public void Contains_NothingAllowed_MatchesNothing()
        {
            Assert.False(AllowedFileTypes.Contains(null, ".mkv"));
            Assert.False(AllowedFileTypes.Contains([], ".mkv"));
        }

        [Fact]
        public void WithCommon_AddsOnlyTheMissingTypes_AtTheEnd()
        {
            Assert.Equal(".mkv;.avi;" + string.Join(";", AllowedFileTypes.Parse(AllowedFileTypes.Common).Where(t => t is not ".mkv" and not ".avi")),
                AllowedFileTypes.WithCommon(".mkv; .avi"));
            Assert.Equal(AllowedFileTypes.Common, AllowedFileTypes.WithCommon(AllowedFileTypes.Common));
            Assert.Equal(AllowedFileTypes.Common, AllowedFileTypes.WithCommon(null));
        }

        [Fact]
        public void Movie_ListsAVideoWhoseExtensionIsInCapitals()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat (1995)\HEAT.MKV");
            lib.File(@"Heat (1995)\Heat.srt");

            Movie movie = new(System.IO.Path.Combine(lib.Root, "Heat (1995)"), "Heat (1995)", false);

            Assert.Equal(["HEAT.MKV"], [.. movie.MovieFileCollection!.Select(f => f.Name)]);
        }

        [Fact]
        public void Season_ListsAnEpisodeWhoseExtensionIsInCapitals()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Season 1\Show.S01E01.AVI");
            TVShow show = new(System.IO.Path.Combine(lib.Root, "Show"), "Show", false);

            Season season = show.SeasonCollection!.Single();

            Assert.Equal(["Show.S01E01.AVI"], [.. season.EpisodeCollection!.Select(e => e.Name)]);
        }

        [Fact]
        public void TVShow_ListsALooseEpisodeWhoseExtensionIsInCapitals()
        {
            using ScoutHarness lib = new();
            lib.File(@"Show\Show.S01E01.MKV");

            TVShow show = new(System.IO.Path.Combine(lib.Root, "Show"), "Show", false);

            Assert.Contains(show.SeasonCollection!, s => s.IsUnsortedEpisodeCollection);
        }

        // The setting is the user's own text, so ".MKV" typed in capitals still has to find ".mkv" files in a scan.
        [Fact]
        public async Task Scout_AllowedTypeTypedInCapitals_StillProcessesTheFile()
        {
            using ScoutHarness lib = new();
            lib.File(@"Heat\Heat.1995.mkv");
            MovieScout scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(o => o.AllowedFileTypes = [".MKV"]), new MovieXML { ID = "949", Title = "Heat", Year = "1995" });

            await scout.ProcessMovieDirectory(System.IO.Path.Combine(lib.Root, "Heat"));

            Assert.Equal(["Heat.mkv"], [.. lib.Files("Heat (1995)").Where(f => f.EndsWith(".mkv", System.StringComparison.OrdinalIgnoreCase))]);
        }
    }
}
