using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // Trailers, samples and the other suffix extras are never the film; a title that merely contains one of those words is.
    public class ExtraFileNamesTests
    {
        [Theory]
        [InlineData("Heat (1995).mkv", ExtraKind.None)]
        [InlineData("Heat (1995) - Trailer.mkv", ExtraKind.Trailer)]
        [InlineData("Heat (1995)-trailer.mp4", ExtraKind.Trailer)]
        [InlineData("Heat (1995).trailer.mkv", ExtraKind.Trailer)]
        [InlineData("Heat (1995)_trailer.mkv", ExtraKind.Trailer)]
        [InlineData("Heat (1995) trailer.mkv", ExtraKind.Trailer)]
        [InlineData("trailer.mkv", ExtraKind.Trailer)]
        [InlineData("Heat.1995.TRAILER.1080p.mkv", ExtraKind.Trailer)]
        [InlineData("Trailer Park Boys (2006).mkv", ExtraKind.None)]
        [InlineData("Trailer.Park.Boys.2006.mkv", ExtraKind.None)]
        [InlineData("Heat (1995) - Sample.mkv", ExtraKind.Sample)]
        [InlineData("Heat-sample.mkv", ExtraKind.Sample)]
        [InlineData("sample.mkv", ExtraKind.Sample)]
        [InlineData("sample-heat.1995.mkv", ExtraKind.Sample)]
        [InlineData("Sample Size (2019).mkv", ExtraKind.None)]
        [InlineData("Heat (1995)-featurette.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-behindthescenes.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-deleted.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-deletedscene.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-scene.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-clip.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-interview.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-short.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-other.mkv", ExtraKind.Other)]
        [InlineData("Heat (1995)-extra.mkv", ExtraKind.Other)]
        [InlineData("The Other (2001).mkv", ExtraKind.None)]
        [InlineData("Short Circuit (1986).mkv", ExtraKind.None)]
        [InlineData("Heat.Short.mkv", ExtraKind.None)]
        public void AMoviesFileIsClassifiedByItsName(string fileName, ExtraKind expected) =>
            Assert.Equal(expected, ExtraFileNames.Classify(fileName));

        [Theory]
        [InlineData("Show - S01E01 - Pilot.mkv", false)]
        [InlineData("Show.S01E05.The.Other.mkv", false)]
        [InlineData("Show.S01E05.Trailer.Trash.mkv", false)]
        [InlineData("Show - 1x05 - The Short.mkv", false)]
        [InlineData("Show S01E01-featurette.mkv", true)]
        [InlineData("Show S01E01-behindthescenes.mkv", true)]
        [InlineData("Show S01E01-deleted.mkv", true)]
        [InlineData("Show S01E01 - Trailer.mkv", true)]
        [InlineData("Show.S01E01.sample.mkv", true)]
        [InlineData("sample-show.s01e01.mkv", true)]
        public void AnEpisodesFileIsAnExtraOnlyByItsEnding(string fileName, bool expected) =>
            Assert.Equal(expected, ExtraFileNames.IsEpisodeExtra(fileName));
    }
}
