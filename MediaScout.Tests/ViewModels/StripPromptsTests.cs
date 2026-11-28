using MediaScout.ViewModels;
using Xunit;

namespace MediaScout.Tests
{
    // These are the questions users have always seen before a Strip; the UI tests and screenshots rely on the wording.
    public class StripPromptsTests
    {
        [Fact]
        public void EachScopeAsksInTheAgreedWords()
        {
            Assert.Equal("Are you sure you want to delete all Metadata and images for this series (\"Show\")?", StripPrompts.TVShow("Show"));
            Assert.Equal("Are you sure you want to delete all Metadata and images for selected TV Shows?", StripPrompts.TVShows(false));
            Assert.Equal("Are you sure you want to delete all Metadata and images for all TV Shows?", StripPrompts.TVShows(true));
            Assert.Equal("Are you sure you want to delete all Metadata and images for this season (\"Season 1\")?", StripPrompts.Season("Season 1"));
            Assert.Equal("Are you sure you want to delete all Metadata and images for the selected seasons of \"Show\"?", StripPrompts.Seasons("Show", false));
            Assert.Equal("Are you sure you want to delete all Metadata and images for all seasons of \"Show\"?", StripPrompts.Seasons("Show", true));
            Assert.Equal("Are you sure you want to delete all Metadata and images for this episode (\"E1\")?", StripPrompts.Episode("E1"));
            Assert.Equal("Are you sure you want to delete all Metadata and images for the selected episodes of \"Season 1\"?", StripPrompts.Episodes("Season 1", false));
            Assert.Equal("Are you sure you want to delete all Metadata and images for all episodes of \"Season 1\"?", StripPrompts.Episodes("Season 1", true));
            Assert.Equal("Are you sure you want to delete all Metadata and images for this Movie (\"Film\")?", StripPrompts.Movie("Film"));
            Assert.Equal("Are you sure you want to delete all Metadata and images for selected Movies?", StripPrompts.Movies(false));
            Assert.Equal("Are you sure you want to delete all Metadata and images for all Movies?", StripPrompts.Movies(true));
            Assert.Equal("Are you sure you want to delete all Metadata and images for this Movie File (\"f.mkv\")?", StripPrompts.MovieFile("f.mkv"));
            Assert.Equal("Are you sure you want to delete all Metadata and images for the selected Movie Files of \"Film\"?", StripPrompts.MovieFiles("Film", false));
            Assert.Equal("Are you sure you want to delete all Metadata and images for all Movie Files of \"Film\"?", StripPrompts.MovieFiles("Film", true));
        }

        [Fact]
        public void ADeepStripSaysSoAfterTheQuestion()
        {
            Assert.Equal("Are you sure you want to delete all Metadata and images for all Movies? (Deep Strip)", StripPrompts.WithDeepStrip(StripPrompts.Movies(true), true));
            Assert.Equal(StripPrompts.Movies(true), StripPrompts.WithDeepStrip(StripPrompts.Movies(true), false));
        }
    }
}
