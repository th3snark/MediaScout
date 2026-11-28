using System.Collections.Generic;
using MediaScout.MetadataService.Common.Http;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests
{
    public class QueryStringHelperTests
    {
        [Fact]
        public void Build_WithNoParameters_ReturnsEmptyString()
        {
            Assert.Equal(string.Empty, QueryStringHelper.Build([]));
        }

        [Fact]
        public void Build_EncodesNamesAndValues_AndJoinsWithAmpersand()
        {
            Dictionary<string, string> parameters = new() { ["q"] = "Tom & Jerry", ["lang"] = "en-GB" };

            Assert.Equal("?q=Tom%20%26%20Jerry&lang=en-GB", QueryStringHelper.Build(parameters));
        }
    }
}
