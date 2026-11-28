using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SearchTitleMatchTests
    {
        [Theory]
        [InlineData("Heat", "Heat")]
        [InlineData("heat", "HEAT")]
        [InlineData("  Heat ", "Heat")]
        [InlineData("The Bridge (2011)", "The Bridge")]
        [InlineData("The Bridge", "The Bridge (2011)")]
        [InlineData("The Bridge (2011) ", "the bridge")]
        public void IsNamed_SameNameIgnoringCaseSpaceAndATrailingYear(string candidate, string term) =>
            Assert.True(SearchTitleMatch.IsNamed(candidate, term));

        [Theory]
        [InlineData("The Big Heat", "Heat")]
        [InlineData("Heat Wave", "Heat")]
        [InlineData("Bridezilla", "The Bridge")]
        [InlineData("The Bridge (2011) Special", "The Bridge")]
        [InlineData("Blade Runner 2049", "Blade Runner")]
        [InlineData(null, "Heat")]
        [InlineData("Heat", null)]
        [InlineData("", "Heat")]
        [InlineData("Heat", " ")]
        public void IsNamed_ALookAlikeOrNothing_IsNotAMatch(string? candidate, string? term) =>
            Assert.False(SearchTitleMatch.IsNamed(candidate, term));

        [Fact]
        public void AnyIsNamed_FindsAMatchAmongSeveralNames() =>
            Assert.True(SearchTitleMatch.AnyIsNamed(["Bron (2011)", null, "The Bridge (2011)"], "The Bridge"));

        [Fact]
        public void AnyIsNamed_WithNoMatchingName_IsFalse() =>
            Assert.False(SearchTitleMatch.AnyIsNamed(["Bron (2011)", "Broen"], "The Bridge"));
    }
}
