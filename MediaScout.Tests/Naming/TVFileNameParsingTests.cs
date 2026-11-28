using MediaScout.Helpers;
using Xunit;

namespace MediaScout.Tests
{
    public class TVFileNameParsingTests
    {
        [Theory]
        [InlineData("Slow Horses - 01E01 - Failure's Contagious.mp4", 1, 1)]
        [InlineData("Slow Horses - 02E05 - Boardroom Politics.mkv", 2, 5)]
        [InlineData("Show - S01E02 - Title.mkv", 1, 2)]
        [InlineData("Show - 1x02 - Title.mkv", 1, 2)]
        [InlineData("Show.S03E10.720p.mkv", 3, 10)]
        public void Parses_season_and_episode(string name, int season, int episode)
        {
            Assert.True(FileNameHelper.TryParseTVFileName(name, out int s, out int e));
            Assert.Equal(season, s);
            Assert.Equal(episode, e);
        }

        [Theory]
        [InlineData("Show - S02.EP03 - Title.mkv", 2, 3)]
        [InlineData("0105 Title.mkv", 1, 5)]
        [InlineData("Title 214.mkv", 2, 14)]
        [InlineData("Show 1x02 S03.EP04.mkv", 3, 4)] // the S##.EP## form wins when two patterns match
        public void Parses_the_other_naming_styles(string name, int season, int episode)
        {
            Assert.True(FileNameHelper.TryParseTVFileName(name, out int s, out int e));
            Assert.Equal(season, s);
            Assert.Equal(episode, e);
        }

        [Fact]
        public void An_episode_number_alone_is_reported_but_is_not_a_full_parse()
        {
            // Callers read the episode number even when the season is unknown.
            Assert.False(FileNameHelper.TryParseTVFileName("05 - Title.mkv", out int season, out int episode));
            Assert.Equal(-1, season);
            Assert.Equal(5, episode);
        }

        [Theory]
        [InlineData("Show - Title.mkv")]
        public void Does_not_misread_non_episode_names(string name)
        {
            Assert.False(FileNameHelper.TryParseTVFileName(name, out _, out _));
        }
    }
}
