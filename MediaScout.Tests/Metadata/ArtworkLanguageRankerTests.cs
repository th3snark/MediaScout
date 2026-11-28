using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class ArtworkLanguageRankerTests
    {
        [Theory]
        [InlineData("eng", "eng", 2)]
        [InlineData(null, "eng", 1)]
        [InlineData("", "eng", 1)]
        [InlineData("spa", "eng", 0)]
        [InlineData("eng", null, 0)]
        [InlineData(null, null, 1)]
        public void LanguageRank_ReturnsExpectedTier(string? artworkLanguage, string? preferredLanguage, int expectedRank)
        {
            Assert.Equal(expectedRank, ArtworkLanguageRanker.LanguageRank(artworkLanguage, preferredLanguage));
        }

        [Fact]
        public void LanguageRank_MatchIsCaseInsensitive()
        {
            Assert.Equal(2, ArtworkLanguageRanker.LanguageRank("ENG", "eng"));
        }
    }
}
