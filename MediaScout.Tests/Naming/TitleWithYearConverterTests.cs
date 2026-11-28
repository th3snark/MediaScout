using MediaScout.Converters;
using Xunit;

namespace MediaScout.Tests
{
    public class TitleWithYearConverterTests
    {
        [Theory]
        [InlineData("Alien", "1979", "Alien (1979)")]
        [InlineData("  Alien ", " 1979 ", "Alien (1979)")]
        [InlineData("The Bridge (2011)", "2011", "The Bridge (2011)")]
        [InlineData("The Bridge (2013) ", "2013", "The Bridge (2013)")]
        [InlineData("The Bridge (2011)", "2013", "The Bridge (2011)")]
        [InlineData("Heat", null, "Heat")]
        [InlineData("Heat", "", "Heat")]
        [InlineData(null, "1995", "")]
        public void Join_AddsTheYearOnlyWhenTheTitleDoesNotAlreadyEndInOne(string? title, string? year, string expected) =>
            Assert.Equal(expected, TitleWithYearConverter.Join(title, year));
    }
}
