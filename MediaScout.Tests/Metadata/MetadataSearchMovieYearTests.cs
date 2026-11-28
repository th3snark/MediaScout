using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.MetadataService.TMDB.v3;
using TmdbModel = MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The year typed in the search dialog. TMDB treats it as a hard filter (any release date, regional ones too), so a wrong year
    // returns other films and hides the one wanted; the search uses it only while something in the results is called what was
    // searched for, and otherwise searches again without it.
    public class MetadataSearchMovieYearTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutMovieYear_" + Guid.NewGuid().ToString("N"));

        public MetadataSearchMovieYearTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private static TmdbModel.MovieSummary Film(int id, string title, string? originalTitle = null) =>
            new() { Id = id, Title = title, OriginalTitle = originalTitle ?? title };

        private static TmdbModel.Page<TmdbModel.MovieSummary> Page(params TmdbModel.MovieSummary[] films) => new() { Results = films };

        /// <summary>Runs the movie search for "Heat" with the typed year; <paramref name="answer"/> says what TMDB returns for a given year (null = no filter).</summary>
        private async Task<List<int?>> SearchAsync(string? typedYear, Func<int?, TmdbModel.Page<TmdbModel.MovieSummary>> answer)
        {
            List<int?> years = [];
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("SearchMovieAsync", (Func<object?[], object?>)(args =>
            {
                // (query, year, language, includeAdult, ct)
                int? year = (int?)args[1];
                years.Add(year);
                return Task.FromResult(answer(year));
            })));
            IDialogService dialogs = FakeService.Create<IDialogService>(
                ("ShowSearchTermPrompt", (DecisionType.Continue, (string?)"Heat", typedYear, (string?)null)),
                ("ShowSearchResultSelection", (DecisionType.Cancel, (object?)null)));
            MetadataSearchService service = new(tmdb, FakeService.Create<ITVDBMetadataService>(), dialogs, new WeakReferenceMessenger());

            await service.SearchForIdAsync(new Movie(_dir, "Heat", false), true, "Heat", null, false, true, TestContext.Current.CancellationToken);

            return years;
        }

        [Fact]
        public async Task AYearThatFindsTheFilm_IsUsedAndNothingElseIsAsked()
        {
            List<int?> years = await SearchAsync("1996", year => year == 1996 ? Page(Film(949, "Heat"), Film(2, "Midnight Heat")) : Page());

            Assert.Equal([1996], years);
        }

        [Fact]
        public async Task AWrongYear_ThatOnlyReturnsLookAlikes_FallsBackToASearchWithoutIt()
        {
            // Heat (1995) was never released in 1994; TMDB answers with other films that merely contain the word.
            List<int?> years = await SearchAsync("1994", year => year == 1994 ? Page(Film(1, "The Big Heat"), Film(2, "Downtown Heat")) : Page(Film(949, "Heat")));

            Assert.Equal([1994, null], years);
        }

        [Fact]
        public async Task AYearThatReturnsNothing_FallsBackToASearchWithoutIt()
        {
            List<int?> years = await SearchAsync("1994", year => year == 1994 ? Page() : Page(Film(949, "Heat")));

            Assert.Equal([1994, null], years);
        }

        [Fact]
        public async Task AFilmKnownByItsOriginalTitle_CountsAsFound()
        {
            List<int?> years = await SearchAsync("1995", _ => Page(Film(3, "Heat", originalTitle: "Heat")));

            Assert.Single(years);
        }

        [Fact]
        public async Task AMatchOnTheOriginalTitleAlone_CountsAsFound()
        {
            List<int?> years = await SearchAsync("1995", _ => Page(Film(5, "Eiskalte Leidenschaft", originalTitle: "Heat")));

            Assert.Single(years);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("95")]
        [InlineData("19955")]
        public async Task ABlankOrUnusableYear_SearchesOnceWithoutIt(string? typedYear)
        {
            List<int?> years = await SearchAsync(typedYear, _ => Page(Film(949, "Heat")));

            Assert.Equal([null], years);
        }
    }
}
