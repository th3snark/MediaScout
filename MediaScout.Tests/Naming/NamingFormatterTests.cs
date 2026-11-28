using System;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class NamingFormatterTests
    {
        [Theory]
        [InlineData("{0} ({1})", "The Bridge (2011)", "2011", "The Bridge (2011)")]
        [InlineData("{0} ({1})", "The Bridge", "2011", "The Bridge (2011)")]
        [InlineData("{0} ({1})", "The Bridge", null, "The Bridge")]
        [InlineData("{0}", "The Bridge (2011)", "2011", "The Bridge (2011)")]
        [InlineData("{0} - ({1})", "Heat", null, "Heat")]
        [InlineData("{0} ({1})", "2012", "2009", "2012 (2009)")]
        [InlineData("{0} ({1})", "Dracula 2000", "2000", "Dracula 2000 (2000)")]
        [InlineData("{0} ({1})", "1984", "1984", "1984 (1984)")]
        public void FormatFolderName_Series(string format, string title, string? year, string expected)
        {
            Assert.Equal(expected, NamingFormatter.FormatFolderName(format, new object?[] { title, year }, "-"));
        }

        [Theory]
        [InlineData("Season {1} ({2})", "2023", "2023", "Season 2023")]
        [InlineData("Season {1} ({2})", "4", "2011", "Season 4 (2011)")]
        [InlineData("Specials ({2}-{3})", "0", "2005", "Specials (2005-2005)")]
        public void FormatFolderName_Season(string format, string seasonNumber, string startYear, string expected)
        {
            object?[] args = { "Storyville", seasonNumber, startYear, startYear, null };
            Assert.Equal(expected, NamingFormatter.FormatFolderName(format, args, "-", isSeasonFolder: true));
        }

        [Fact]
        public void FormatFolderName_ReplacesInvalidCharacters()
        {
            Assert.Equal("Mission - Impossible", NamingFormatter.FormatFolderName("{0}", new object?[] { "Mission: Impossible" }, "-"));
        }

        [Fact]
        public void FormatFileName_DropsRepeatedYearButKeepsEmptyBracketsBehaviour()
        {
            Assert.Equal("The Bridge (2011) - 04x01 - Episode", NamingFormatter.FormatFileName("{0} - {1}x{3} - {2}", new object?[] { "The Bridge (2011)", "04", "Episode", "01" }, "-"));
            Assert.Equal("Show - 04x01 - Ep (2011)", NamingFormatter.FormatFileName("{0} - {1}x{3} - {2} ({9})", new object?[] { "Show", "04", "Ep", "01", null, null, null, null, null, "2011" }, "-"));
            Assert.Equal("Show ()", NamingFormatter.FormatFileName("{0} ({1})", new object?[] { "Show", null }, "-"));
        }

        [Fact]
        public void Format_InvalidFormat_Throws()
        {
            Assert.Throws<FormatException>(() => NamingFormatter.FormatFolderName("{0} {", new object?[] { "x" }, "-"));
            Assert.Throws<FormatException>(() => NamingFormatter.FormatFileName("{5}", new object?[] { "x" }, "-"));
        }
    }
}
