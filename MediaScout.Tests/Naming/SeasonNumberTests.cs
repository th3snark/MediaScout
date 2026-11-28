using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SeasonNumberTests
    {
        private const string SeasonKeywords = "Season|Seasons";
        private const string SpecialsKeywords = "Special|Specials";

        [Theory]
        [InlineData("Season 04", 4)]
        [InlineData("The Bridge (2011) - Season 04 (2011)", 4)]
        [InlineData("Specials", 0)]
        [InlineData("special", 0)]
        [InlineData("2023", 2023)]
        [InlineData("Unsorted Episodes", -1)]
        public void GetSeasonNumber_DefaultSpecialFormat(string folder, int expected)
        {
            Assert.Equal(expected, FileSystemHelper.GetSeasonNumber(folder, SeasonKeywords, SpecialsKeywords, "Specials", 2));
        }

        [Theory]
        [InlineData("Specials (2005-2023)", 0)]
        [InlineData("Specials (2005-2005)", 0)]
        [InlineData("Specials (-)", 0)]
        [InlineData("Season 03", 3)]
        [InlineData("Season 2023", 2023)]
        public void GetSeasonNumber_SpecialFormatWithYears_YearIsNotTheSeason(string folder, int expected)
        {
            Assert.Equal(expected, FileSystemHelper.GetSeasonNumber(folder, SeasonKeywords, SpecialsKeywords, "Specials ({2}-{3})", 2));
        }

        [Fact]
        public void GetSeasonNumber_SeasonKeywordWinsEvenWhenSpecialFormatIsBroad()
        {
            Assert.Equal(4, FileSystemHelper.GetSeasonNumber("Show - Season 04", SeasonKeywords, SpecialsKeywords, "{0} - Specials", 2));
            Assert.Equal(0, FileSystemHelper.GetSeasonNumber("Show - Specials", SeasonKeywords, SpecialsKeywords, "{0} - Specials", 2));
        }

        [Fact]
        public void TryGetSeasonNumberByKeyword_DoesNotFallBackToOtherDigits()
        {
            Assert.Null(FileSystemHelper.TryGetSeasonNumberByKeyword("Specials (2005-2023)", SeasonKeywords));
            Assert.Equal(4, FileSystemHelper.TryGetSeasonNumberByKeyword("Season 04 (2011)", SeasonKeywords));
        }

        [Fact]
        public void IsSpecialsFolderName_MatchesKeywordOrFormatShape()
        {
            Assert.True(FileSystemHelper.IsSpecialsFolderName("Specials", SpecialsKeywords, "Extras", 2));
            Assert.True(FileSystemHelper.IsSpecialsFolderName("Extras", SpecialsKeywords, "Extras", 2));
            Assert.False(FileSystemHelper.IsSpecialsFolderName("Season 01", SpecialsKeywords, "Extras", 2));
            Assert.False(FileSystemHelper.IsSpecialsFolderName("Season 01", SpecialsKeywords, "", 2));
        }
    }
}
