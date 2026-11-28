using System;
using System.IO;
using MediaScout.Models.XML;
using Xunit;
using Movie = MediaScout.GUITypes.Movie;

namespace MediaScout.Tests
{
    // The Process All dialog's row: whether a movie's search result can be taken as it is, needs the user to look, or is skipped.
    public class MoviesSearchTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MediaScoutSearchRow_" + Guid.NewGuid().ToString("N"));

        public MoviesSearchTests() => Directory.CreateDirectory(_folder);

        public void Dispose()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }

        private MoviesSearch Row(params MovieXML[] results) => new(new Movie(_folder, "Heat (1995)", false), results);

        private static MovieXML Result(string? title, string? year) => new() { Title = title, Year = year };

        [Fact]
        public void OneCompleteResult_IsTakenAsItIsOnceItIsChosen()
        {
            MovieXML result = Result("Heat", "1995");
            MoviesSearch row = Row(result);

            // Until a result is chosen the row waits for the user, even when there is only one to choose.
            Assert.True(row.HasSearch);
            Assert.True(row.NeedsAttention);
            Assert.True(row.Skip);

            row.SelectedMovieXML = result;

            Assert.False(row.NeedsAttention);
            Assert.False(row.Skip);
        }

        [Fact]
        public void NoResults_NeedAttentionAndAreSkipped()
        {
            MoviesSearch row = Row();

            Assert.False(row.HasSearch);
            Assert.True(row.NeedsAttention);
            Assert.True(row.Skip);
        }

        [Theory]
        [InlineData(null, "1995")]
        [InlineData("", "1995")]
        [InlineData("Heat", null)]
        [InlineData("Heat", "")]
        public void AResultMissingItsTitleOrYear_NeedsAttentionAndIsSkipped(string? title, string? year)
        {
            MoviesSearch row = Row(Result(title, year));

            Assert.True(row.NeedsAttention);
            Assert.True(row.Skip);
        }

        [Fact]
        public void SeveralResults_NeedAttention_AndTheFirstIsOffered()
        {
            MoviesSearch row = Row(Result("Heat", "1995"), Result("Heat", "2023"));

            Assert.True(row.HasSearch);
            Assert.NotNull(row.SelectedMovieXML);
            Assert.True(row.NeedsAttention);
            Assert.Equal(["Heat"], Assert.IsType<string[]>(row.Titles));
        }

        [Fact]
        public void ChoosingOneOfSeveralResults_ClearsTheSkip_ButStillNeedsAttention()
        {
            MoviesSearch row = Row(Result("Heat", "1995"), Result("Heat", "2023"));

            row.SelectedMovieXML = row.SearchResults[1];

            Assert.False(row.Skip);
            Assert.True(row.NeedsAttention);
        }

        [Fact]
        public void TheTitlesOfAChosenResult_IncludeItsAlternativeTitles()
        {
            MovieXML result = Result("Heat", "1995");
            result.AlternativeTitles.Add("Heat (Director's Cut)");
            MoviesSearch row = Row(result);

            row.SelectedMovieXML = result;

            Assert.Equal(["Heat", "Heat (Director's Cut)"], Assert.IsType<string[]>(row.Titles));
        }
    }
}
