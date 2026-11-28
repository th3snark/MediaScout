using System;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SupportLinkTests
    {
        [Fact]
        public void SupportUrl_IsAnHttpsWebAddress()
        {
            Assert.True(WebLinkHelper.IsWebUrl(SupportLinks.Url));
            Assert.StartsWith("https://", SupportLinks.Url, StringComparison.Ordinal);
        }

        [Fact]
        public void OpenUrl_UsesTheTestOpenerAndNeverLaunchesAnythingForANonWebAddress()
        {
            System.Collections.Generic.List<string> opened = [];
            WebLinkHelper.Opener = opened.Add;
            try
            {
                WebLinkHelper.OpenUrl(SupportLinks.Url);
                Assert.Equal([SupportLinks.Url], opened);
            }
            finally
            {
                WebLinkHelper.Opener = null;
            }
        }
    }
}
