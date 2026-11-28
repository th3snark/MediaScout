using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class DuplicateYearTests
    {
        [Theory]
        [InlineData("The Bridge (2011) (2011)", "The Bridge (2011)")]
        [InlineData("The Bridge [2011] (2011)", "The Bridge [2011]")]
        [InlineData("The Bridge (2011) - Season 04 (2011)", "The Bridge (2011) - Season 04")]
        [InlineData("Show (2011) - 01x01 - Pilot (2011)", "Show (2011) - 01x01 - Pilot")]
        public void RemoveDuplicateYears_DropsLaterBracketedRepeatOfABracketedYear(string input, string expected)
        {
            Assert.Equal(expected, FileSystemHelper.RemoveDuplicateYears(input));
        }

        // A title that merely contains its own release year keeps the bracketed year that tells versions apart.
        [Theory]
        [InlineData("Dracula 2000 (2000)")]
        [InlineData("1984 (1984)")]
        [InlineData("The Bridge 2011 (2011)")]
        [InlineData("Season 2023 (2023)")]
        [InlineData("Storyville (2003) - 2023x01 - A Film (2023)")]
        public void RemoveDuplicateYears_DefaultKeepsABracketedYearThatOnlyRepeatsABareNumber(string input)
        {
            Assert.Equal(input, FileSystemHelper.RemoveDuplicateYears(input));
        }

        [Theory]
        [InlineData("Season 2023 (2023)", "Season 2023")]
        [InlineData("The Bridge 2011 (2011)", "The Bridge 2011")]
        [InlineData("Season 04 (2018)", "Season 04 (2018)")]
        public void RemoveDuplicateYears_SeasonFolderCountsTheBareSeasonNumber(string input, string expected)
        {
            Assert.Equal(expected, FileSystemHelper.RemoveDuplicateYears(input, countBareYears: true));
        }

        [Theory]
        [InlineData("The Bridge (2011)")]
        [InlineData("The Bridge (2011) (2012)")]
        [InlineData("2012 (2009)")]
        [InlineData("1984 (1984)")]
        [InlineData("Specials (2005-2023)")]
        [InlineData("Season 2023 (2022)")]
        [InlineData("Heat (1995)")]
        public void RemoveDuplicateYears_LeavesDistinctYearsAlone(string input)
        {
            Assert.Equal(input, FileSystemHelper.RemoveDuplicateYears(input));
        }

        [Theory]
        [InlineData("Show - 1x01 - Pilot #2.mkv", "Show - 1x01 - Pilot", ".mkv", true)]
        [InlineData("Show - 1x01 - Pilot #17.mkv", "Show - 1x01 - Pilot", ".mkv", true)]
        [InlineData("show - 1x01 - pilot #2.MKV", "Show - 1x01 - Pilot", ".mkv", true)]
        [InlineData("Show - 1x01 - Pilot.mkv", "Show - 1x01 - Pilot", ".mkv", false)]
        [InlineData("Show - 1x01 - Pilot #2 extra.mkv", "Show - 1x01 - Pilot", ".mkv", false)]
        [InlineData("Other - 1x01 - Pilot #2.mkv", "Show - 1x01 - Pilot", ".mkv", false)]
        public void IsNumberedDuplicateName_RecognisesOnlyANumberedCopyOfTheWantedName(string current, string wanted, string extension, bool expected)
        {
            Assert.Equal(expected, FileSystemHelper.IsNumberedDuplicateName(current, wanted, extension));
        }
    }
}
