using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class WebLinkHelperTests
    {
        [Theory]
        [InlineData("https://www.themoviedb.org/movie/1", true)]
        [InlineData("http://example.test/a.jpg", true)]
        [InlineData("HTTPS://EXAMPLE.TEST/", true)]
        [InlineData("file:///C:/Windows/System32/calc.exe", false)]
        [InlineData(@"C:\Windows\System32\calc.exe", false)]
        [InlineData(@"\\server\share\run.exe", false)]
        [InlineData("calc.exe", false)]
        [InlineData("ms-msdt:/id PCWDiagnostic", false)]
        [InlineData("javascript:alert(1)", false)]
        [InlineData("ftp://example.test/a", false)]
        [InlineData("/relative/path", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsWebUrl_AllowsOnlyHttpAndHttps(string? url, bool expected)
        {
            Assert.Equal(expected, WebLinkHelper.IsWebUrl(url));
        }
    }
}
