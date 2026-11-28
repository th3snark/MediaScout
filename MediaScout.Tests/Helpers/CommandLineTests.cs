using System.Linq;
using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class CommandLineTests
    {
        [Theory]
        [InlineData("/Maximized", StartupAction.Maximize)]
        [InlineData("/Tab:Movies", StartupAction.ShowMovies)]
        [InlineData("/Tab:TVSeries", StartupAction.ShowTVSeries)]
        [InlineData("/Tab:Music", StartupAction.ShowUnknownTab)]
        [InlineData("/Tab", StartupAction.ShowUnknownTab)]
        [InlineData("/Pause", StartupAction.Pause)]
        [InlineData("/Cancel", StartupAction.Cancel)]
        [InlineData("/CancelAll", StartupAction.CancelAll)]
        [InlineData("/Nonsense", StartupAction.Unrecognised)]
        [InlineData("Movies", StartupAction.Unrecognised)]
        public void EachSwitchMeansOneThing(string argument, StartupAction expected)
        {
            Assert.Equal([expected], CommandLine.Parse([argument]));
        }

        [Fact]
        public void SeveralSwitchesComeBackInTheOrderGiven()
        {
            Assert.Equal(
                [StartupAction.ShowTVSeries, StartupAction.Maximize, StartupAction.Pause],
                CommandLine.Parse(["/Tab:TVSeries", "/Maximized", "/Pause"]));
        }

        [Fact]
        public void NoArgumentsMeansNothingToDo()
        {
            Assert.Empty(CommandLine.Parse([]));
        }

        [Fact]
        public void AValueOnASwitchThatTakesNoneIsIgnored()
        {
            // Only the part before the last colon names the switch.
            Assert.Equal([StartupAction.Pause], CommandLine.Parse(["/Pause"]).ToArray());
            Assert.Equal([StartupAction.Pause], CommandLine.Parse(["/Pause:now"]).ToArray());
        }
    }
}
