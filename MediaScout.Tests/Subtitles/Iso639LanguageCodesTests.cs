using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class Iso639LanguageCodesTests
    {
        [Theory]
        [InlineData("en", "English")]
        [InlineData("EN", "English")]
        [InlineData("fr", "French")]
        [InlineData("de", "German")]
        [InlineData("pt", "Portuguese")]
        [InlineData("ja", "Japanese")]
        [InlineData("ko", "Korean")]
        public void NamesByCode_RecognizedCode_ReturnsExpectedName(string code, string expectedName)
        {
            Assert.True(Iso639LanguageCodes.NamesByCode.TryGetValue(code, out string? name));
            Assert.Equal(expectedName, name);
        }

        // Regression guard for a real user report: entering the 3-letter ISO 639-2 codes "POR"/"JPN"/
        // "KOR" (instead of the 2-letter ISO 639-1 codes this app actually uses) plus a bogus "XX"
        // produced no feedback at all - this table is what the Settings > Subtitles Languages field's
        // validation checks entered codes against, so none of these must be treated as valid.
        [Theory]
        [InlineData("POR")]
        [InlineData("JPN")]
        [InlineData("KOR")]
        [InlineData("XX")]
        [InlineData("")]
        public void NamesByCode_UnrecognizedCode_IsNotPresent(string code)
        {
            Assert.False(Iso639LanguageCodes.NamesByCode.ContainsKey(code));
        }
    }
}
