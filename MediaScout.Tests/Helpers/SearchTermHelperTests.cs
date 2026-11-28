using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    // The search term MediaScout offers for a folder or file name, using the default SearchTermFilters.
    public class SearchTermHelperTests
    {
        [Theory]
        [InlineData("1923", "1923")]
        [InlineData("1670", "1670")]
        [InlineData("2012", "2012")]
        [InlineData("1923 (2022)", "1923")]
        [InlineData("  1917  ", "1917")]
        [InlineData("1923.", "1923")]
        public void ANameThatIsOnlyANumber_IsKept(string name, string expected) =>
            Assert.Equal(expected, SearchTermHelper.GetSearchTerm(name));

        [Theory]
        [InlineData("Alien 1979", "Alien")]
        [InlineData("The.Bridge (2011)", "The Bridge")]
        [InlineData("Slow_Horses", "Slow Horses")]
        [InlineData("Heat", "Heat")]
        public void OrdinaryNames_AreCleanedAsBefore(string name, string expected) =>
            Assert.Equal(expected, SearchTermHelper.GetSearchTerm(name));

        // A Plex edition tag names the cut, not the film, so it is not part of what is searched for.
        [Theory]
        [InlineData("Blade Runner (1982) {edition-Final Cut}", "Blade Runner")]
        [InlineData("Blade Runner {edition-Director's Cut}", "Blade Runner")]
        [InlineData("Blade Runner (1982) {EDITION-Final Cut}", "Blade Runner")]
        public void AnEditionTag_IsLeftOutOfTheSearchTerm(string name, string expected) =>
            Assert.Equal(expected, SearchTermHelper.GetSearchTerm(name));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void NothingIn_IsNothingOut(string? name) =>
            Assert.Equal(name, SearchTermHelper.GetSearchTerm(name));

        [Fact]
        public void ANameOfOnlyPunctuation_FallsBackToItself() =>
            Assert.Equal("...", SearchTermHelper.GetSearchTerm("..."));
    }
}
