using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class SafePathComponentTests
    {
        [Theory]
        [InlineData("..", "_")]
        [InlineData(".", "_")]
        [InlineData("...", "_")]
        [InlineData(" . ", "_")]
        [InlineData("CON", "_CON")]
        [InlineData("nul", "_nul")]
        [InlineData("COM1", "_COM1")]
        [InlineData("Lpt9", "_Lpt9")]
        [InlineData("CON.final", "_CON.final")]
        [InlineData("AUX ", "_AUX")]
        [InlineData("Marvel's Agents of S.H.I.E.L.D.", "Marvel's Agents of S.H.I.E.L.D")]
        [InlineData("Heat ", "Heat")]
        [InlineData("Console", "Console")]
        [InlineData("COM10", "COM10")]
        [InlineData("The Bridge (2011)", "The Bridge (2011)")]
        public void Folder_NamesAreMadeCreatable(string name, string expected)
        {
            Assert.Equal(expected, FileSystemHelper.MakeSafePathComponent(name, trimEnd: true));
        }

        [Theory]
        [InlineData("CON", "_CON")]
        [InlineData("PRN.2", "_PRN.2")]
        [InlineData("Show - S01E01 - Title.", "Show - S01E01 - Title.")]
        [InlineData("Console", "Console")]
        public void File_NamesKeepTrailingDotsButAvoidDeviceNames(string name, string expected)
        {
            Assert.Equal(expected, FileSystemHelper.MakeSafePathComponent(name, trimEnd: false));
        }

        [Fact]
        public void Formatter_NeverReturnsAParentReferenceOrDeviceName()
        {
            Assert.Equal("_", NamingFormatter.FormatFolderName("{0}", new object?[] { ".." }, "-"));
            Assert.Equal("_NUL", NamingFormatter.FormatFolderName("{0}", new object?[] { "NUL" }, "-"));
            Assert.Equal("_CON", NamingFormatter.FormatFileName("{0}", new object?[] { "CON" }, "-"));
        }
    }
}
