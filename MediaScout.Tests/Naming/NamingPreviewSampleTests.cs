using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class NamingPreviewSampleTests
    {
        private static NamingPreviewSample Bridge() => new()
        {
            Title = "The Bridge (2011)",
            Year = "2011",
            SeasonNumber = 4,
            SeasonStartYear = "2018",
            SeasonEndYear = "2018",
            EpisodeName = "Spook Street"
        };

        [Fact]
        public void TvPreviews_MatchTheRealPipeline()
        {
            NamingPreviewSample sample = Bridge();

            Assert.Equal("The Bridge (2011)", sample.PreviewTvFolder("{0} ({1})"));
            Assert.Equal("Season 04 (2018)", sample.PreviewSeason("Season {1} ({2})"));
            Assert.Equal("Specials", sample.PreviewSpecials("Specials"));
            Assert.Equal("The Bridge (2011) - 04x01 - Spook Street.mkv", sample.PreviewTvFile("{0} - {1}x{3} - {2}"));
        }

        [Fact]
        public void TvPreview_OfAShowWhoseEpisodesHaveNoMetadataYet_UsesTheSampleEpisodeName_NotTheFileName()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NamingPreview_" + System.Guid.NewGuid().ToString("N"));
            string showDir = System.IO.Path.Combine(root, "The Bridge");
            string seasonDir = System.IO.Path.Combine(showDir, "Season 1");
            System.IO.Directory.CreateDirectory(seasonDir);
            System.IO.File.WriteAllText(System.IO.Path.Combine(seasonDir, "The.Bridge.S01E01.mkv"), "x");
            try
            {
                MediaScout.GUITypes.TVShow show = new(showDir, "The Bridge", false) { SeasonCollection = [] };
                show.SeasonCollection.Add(new MediaScout.GUITypes.Season(seasonDir, "Season 1", show, false));

                NamingPreviewSample sample = NamingPreviewSample.FromTVShow(show);

                Assert.Equal("Episode Name", sample.EpisodeName);
                Assert.Equal("The Bridge - 1x01 - Episode Name.mkv", sample.PreviewTvFile("{0} - {1}x{3} - {2}"));
            }
            finally
            {
                System.IO.Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public void StoryvilleSeasonNumberedByYear_DoesNotRepeatTheYear()
        {
            NamingPreviewSample sample = new() { Title = "Storyville", Year = "2003", SeasonNumber = 2023, SeasonStartYear = "2023", SeasonEndYear = "2023", SeasonNumZeroPadding = 2 };

            Assert.Equal("Season 2023", sample.PreviewSeason("Season {1} ({2})"));
        }

        [Fact]
        public void MoviePreviews_UseMovieArgs()
        {
            NamingPreviewSample sample = new() { Title = "Heat", Year = "1995" };

            Assert.Equal("Heat (1995)", sample.PreviewMovieFolder("{0} ({1})"));
            Assert.Equal("Heat 1080p.mkv", sample.PreviewMovieFile("{0} {2}"));
        }

        [Theory]
        [InlineData("Season {1}", false)]
        [InlineData("Season {1} ({2})", false)]
        [InlineData("{0} - Season {1}", false)]
        [InlineData("{1}", false)]
        [InlineData("Series {1}", false)]
        [InlineData("{0} ({2})", true)]
        [InlineData("Extras", true)]
        public void SeasonDetectionWarning_FlagsFormatsWithoutTheSeasonKeywordOrNumber(string format, bool warns)
        {
            NamingPreviewSample sample = new() { Title = "Storyville", Year = "2003", SeasonNumber = 2023, SeasonStartYear = "2023", SeasonEndYear = "2023" };

            Assert.Equal(warns, sample.SeasonDetectionWarning(format) != null);
        }

        [Theory]
        [InlineData("Specials", false)]
        [InlineData("Special", false)]
        [InlineData("Extras", true)]
        [InlineData("{0} - Specials", false)] // the keyword as a word of its own
        [InlineData("{0} ({2}) - Specials", false)]
        [InlineData("{0} - Bonus", true)]
        public void SpecialsDetectionWarning_FlagsFormatsTheListCouldNotRecogniseWithTheGlobalFormat(string format, bool warns)
        {
            NamingPreviewSample sample = new() { Title = "Storyville", Year = "2003" };

            Assert.Equal(warns, sample.SpecialsDetectionWarning(format) != null);
        }

        [Fact]
        public void SpecialsDetectionWarning_AcceptsTheShapeOfTheGlobalFormat()
        {
            NamingPreviewSample sample = new() { Title = "Storyville", Year = "2003", SpecialsStartYear = "2005", SpecialsEndYear = "2023", GlobalSpecialFormat = "Specials ({2}-{3})" };

            Assert.Null(sample.SpecialsDetectionWarning("Specials ({2}-{3})"));
            Assert.NotNull(sample.SpecialsDetectionWarning("Extras"));
        }

        [Fact]
        public void DetectionWarnings_DoNotThrowOnInvalidFormats()
        {
            NamingPreviewSample sample = new() { Title = "x" };

            Assert.Null(sample.SeasonDetectionWarning("{0"));
            Assert.Null(sample.SpecialsDetectionWarning("{9}"));
        }

        [Fact]
        public void Safe_ReportsInvalidFormats()
        {
            NamingPreviewSample sample = Bridge();

            Assert.Equal("invalid", NamingPreviewSample.Safe(() => sample.PreviewTvFolder("{0} {")));
            Assert.Equal("invalid", NamingPreviewSample.Safe(() => sample.PreviewSeason("{9}")));
            Assert.Equal("invalid", NamingPreviewSample.Safe(() => sample.PreviewTvFolder("")));
        }
    }
}
