using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class OpenSubtitlesAccessTests
    {
        [Fact]
        public void ADevelopersOwnKey_IsUsedInPreferenceToTheBuiltInOne()
        {
            Assert.Equal("devkey123", OpenSubtitlesAccess.ResolveApplicationKey("  devkey123 "));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("USER-SECRET")]
        [InlineData("user-secret")]
        public void AMissingKeyOrThePlaceholder_FallsBackToTheBuiltInKey(string? configured)
        {
            Assert.Equal(OpenSubtitlesAccess.ApplicationKey, OpenSubtitlesAccess.ResolveApplicationKey(configured));
        }

        [Theory]
        [InlineData("abc", true)]
        [InlineData("", false)]
        [InlineData(null, false)]
        [InlineData("USER-SECRET", false)]
        public void OnlyARealKeyCounts(string? key, bool expected)
        {
            Assert.Equal(expected, OpenSubtitlesAccess.HasKey(key));
        }

        [Fact]
        public void TheCredit_IsTheLineTheirTermsRequire_AndLinksToTheirSite()
        {
            Assert.Equal("Subtitles provided by OpenSubtitles.com", OpenSubtitlesAccess.CreditPrefix + OpenSubtitlesAccess.CreditLinkText);
            Assert.StartsWith("https://", OpenSubtitlesAccess.SiteUrl);
            Assert.Contains("opensubtitles.com", OpenSubtitlesAccess.SiteUrl);
        }
    }
}
