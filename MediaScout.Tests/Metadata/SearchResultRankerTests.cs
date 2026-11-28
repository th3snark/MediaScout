using System;
using System.Collections.Generic;
using System.IO;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Models.XML;
using Xunit;

namespace MediaScout.Tests
{
    // Movie/TVShow both scan their FolderPath on construction (LoadFiles/LoadSeasons), so each
    // helper below backs the instance with a real (empty) temp directory rather than mocking it -
    // SearchResultRanker only ever reads ID/Year off these, so the directory's contents don't matter.
    public class SearchResultRankerTests : IDisposable
    {
        private readonly List<string> _tempFolders = [];

        public void Dispose()
        {
            foreach (string folder in _tempFolders)
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch (IOException)
                {
                    // Best-effort cleanup only.
                }
            }
        }

        private string CreateTempFolder()
        {
            string path = Path.Combine(Path.GetTempPath(), "MediaScoutTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            _tempFolders.Add(path);
            return path;
        }

        private Movie CreateMovie(string? id = null, string? year = null) =>
            new(CreateTempFolder(), "Unused", isUnsortedFileCollection: false) { ID = id, Year = year };

        private TVShow CreateTVShow(string? id = null, string? year = null) =>
            new(CreateTempFolder(), "Unused", isUnsortedEpisodeCollection: false) { ID = id, Year = year };

        // ---- Movie results ----

        [Fact]
        public void SetBestMatchOnTopInMovieResults_NullOrEmptyResultsOrMovie_NoOp()
        {
            object[] results = [new MovieXML { Title = "A" }, new MovieXML { Title = "B" }];
            var original = (MovieXML)results[0];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(null, CreateMovie(), "A");
            SearchResultRanker.SetBestMatchOnTopInMovieResults([], CreateMovie(), "A");
            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, null, "A");

            Assert.Same(original, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_MatchesByID_MovesToFront()
        {
            var target = new MovieXML { ID = "42", Title = "Some Movie" };
            object[] results = [new MovieXML { ID = "1", Title = "Other" }, target];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(id: "42"), "Some Movie");

            Assert.Same(target, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_IDSetButNoMatch_LeavesOrderUnchanged()
        {
            object[] results = [new MovieXML { ID = "1" }, new MovieXML { ID = "2" }];
            var original = (MovieXML)results[0];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(id: "999"), "whatever");

            Assert.Same(original, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_PrefersExactYearAndTitleMatchOverTitleOnlyMatch()
        {
            var titleOnlyMatch = new MovieXML { Title = "Alien", Year = "2005" };
            var yearAndTitleMatch = new MovieXML { Title = "Alien", Year = "1979" };
            object[] results = [new MovieXML { Title = "Other", Year = "1979" }, titleOnlyMatch, yearAndTitleMatch];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(year: "1979"), "Alien");

            Assert.Same(yearAndTitleMatch, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_FallsBackToContainsMatchWithYearOverContainsWithoutYear()
        {
            var containsWithYear = new MovieXML { Title = "Alien Resurrection", Year = "1979" };
            object[] results =
            [
                new MovieXML { Title = "Other", Year = "1979" },
                containsWithYear,
                new MovieXML { Title = "Alien Covenant", Year = null },
            ];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(year: "1979"), "Alien");

            Assert.Same(containsWithYear, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_NoIDOrYear_MatchesExactTitle()
        {
            var exactMatch = new MovieXML { Title = "Alien" };
            object[] results = [new MovieXML { Title = "Other" }, exactMatch];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(), "Alien");

            Assert.Same(exactMatch, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInMovieResults_NoIDOrYear_FallsBackToContainsMatch()
        {
            var containsMatch = new MovieXML { Title = "Alien Covenant" };
            object[] results = [new MovieXML { Title = "Other" }, containsMatch];

            SearchResultRanker.SetBestMatchOnTopInMovieResults(results, CreateMovie(), "Alien");

            Assert.Same(containsMatch, results[0]);
        }

        // ---- TV show results ----

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_NullOrEmptyResultsOrShow_NoOp()
        {
            object[] results = [new TVShowXML { SeriesName = "A" }, new TVShowXML { SeriesName = "B" }];
            var original = (TVShowXML)results[0];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(null, CreateTVShow(), "A");
            SearchResultRanker.SetBestMatchOnTopInTVShowResults([], CreateTVShow(), "A");
            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, null, "A");

            Assert.Same(original, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_MatchesByID_MovesToFront()
        {
            var target = new TVShowXML { ID = "42", SeriesName = "Some Show" };
            object[] results = [new TVShowXML { ID = "1", SeriesName = "Other" }, target];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, CreateTVShow(id: "42"), "Some Show");

            Assert.Same(target, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_IDSetButNoMatch_LeavesOrderUnchanged()
        {
            object[] results = [new TVShowXML { ID = "1" }, new TVShowXML { ID = "2" }];
            var original = (TVShowXML)results[0];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, CreateTVShow(id: "999"), "whatever");

            Assert.Same(original, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_PrefersExactYearAndTitleMatchOverTitleOnlyMatch()
        {
            var titleOnlyMatch = new TVShowXML { SeriesName = "Bron/Broen", Year = "2013" };
            var yearAndTitleMatch = new TVShowXML { SeriesName = "Bron/Broen", Year = "2011" };
            object[] results = [new TVShowXML { SeriesName = "Other", Year = "2011" }, titleOnlyMatch, yearAndTitleMatch];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, CreateTVShow(year: "2011"), "Bron/Broen");

            Assert.Same(yearAndTitleMatch, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_NoIDOrYear_MatchesOnAliasWhenTitleDiffers()
        {
            var aliasMatch = new TVShowXML { SeriesName = "Bron/Broen", Aliases = new[] { "The Bridge" } };
            object[] results = [new TVShowXML { SeriesName = "Other" }, aliasMatch];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, CreateTVShow(), "The Bridge");

            Assert.Same(aliasMatch, results[0]);
        }

        [Fact]
        public void SetBestMatchOnTopInTVShowResults_NoIDOrYear_FallsBackToContainsMatch()
        {
            var containsMatch = new TVShowXML { SeriesName = "Bron/Broen (2011)" };
            object[] results = [new TVShowXML { SeriesName = "Other" }, containsMatch];

            SearchResultRanker.SetBestMatchOnTopInTVShowResults(results, CreateTVShow(), "Bron/Broen");

            Assert.Same(containsMatch, results[0]);
        }
    }
}
