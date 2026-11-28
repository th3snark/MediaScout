using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.SmokeTests
{
    /// <summary>
    /// Live-API coverage for TMDB v3, the counterpart to the TVDB smoke tests
    /// (BasicTest never exercised TMDB, so there's nothing from it to replay here).
    /// Skips (rather than fails) when Services:TMDBServiceSettingsV3:AuthToken isn't
    /// configured via `dotnet user-secrets set` against this project.
    /// </summary>
    public class TMDBSmokeTests : IClassFixture<TMDBSmokeTestFixture>
    {
        private readonly TMDBSmokeTestFixture _fixture;

        public TMDBSmokeTests(TMDBSmokeTestFixture fixture)
        {
            _fixture = fixture;
        }

        private void SkipIfNotConfigured()
        {
            if (!_fixture.HasApiKey)
            {
                Assert.Skip("Services:TMDBServiceSettingsV3:AuthToken is not configured in user secrets.");
            }
        }

        [Fact]
        public async Task SearchMovieAsync_FindsTheMatrix()
        {
            SkipIfNotConfigured();

            var page = await _fixture.Service.SearchMovieAsync("The Matrix", cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(page.Results);
        }

        [Fact]
        public async Task SearchMovieAsync_YearIsAHardFilter_AWrongYearHidesTheFilm()
        {
            SkipIfNotConfigured();

            // Verified live on 15-Nov-2026: TMDB's year matches any release date (regional ones included), and a wrong year
            // answers with other films rather than nothing. Heat (id 949, 1995) shows for 1995 and 1996 but not 1994, which is
            // why MediaScout falls back to a search without the year when nothing in the filtered results is called "Heat".
            var in1995 = await _fixture.Service.SearchMovieAsync("Heat", 1995, cancellationToken: TestContext.Current.CancellationToken);
            var in1994 = await _fixture.Service.SearchMovieAsync("Heat", 1994, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Contains(in1995.Results, m => m.Id == 949);
            Assert.NotEmpty(in1994.Results);
            Assert.DoesNotContain(in1994.Results, m => m.Id == 949);
        }

        [Fact]
        public async Task GetMovieByIdAsync_ReturnsTheMatrix()
        {
            SkipIfNotConfigured();

            var movie = await _fixture.Service.GetMovieByIdAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(603, movie.Id);
        }

        [Fact]
        public async Task FindByExternalIdAsync_FindsTheMatrixByItsImdbId()
        {
            SkipIfNotConfigured();

            var found = await _fixture.Service.FindByExternalIdAsync("tt0133093", "imdb_id", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Contains(found.MovieResults, m => m.Id == 603);
        }

        [Fact]
        public async Task SearchTVShowAsync_FindsBigBangTheory()
        {
            SkipIfNotConfigured();

            var page = await _fixture.Service.SearchTVShowAsync("The Big Bang Theory", cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(page.Results);
        }

        [Fact]
        public async Task GetTVShowByIdAsync_ReturnsBigBangTheory()
        {
            SkipIfNotConfigured();

            var tvShow = await _fixture.Service.GetTVShowByIdAsync(1418, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1418, tvShow.Id);
        }

        [Fact]
        public async Task GetMovieCreditsAsync_ReturnsCastForTheMatrix()
        {
            SkipIfNotConfigured();

            var credits = await _fixture.Service.GetMovieCreditsAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(credits.Cast);
        }

        [Fact]
        public async Task GetTvAggregateCreditsAsync_ReturnsCrewForBreakingBad()
        {
            SkipIfNotConfigured();

            var credits = await _fixture.Service.GetTvAggregateCreditsAsync(1396, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(credits.Crew);
        }

        [Fact]
        public async Task GetMovieImagesAsync_ReturnsPostersForTheMatrix()
        {
            SkipIfNotConfigured();

            var images = await _fixture.Service.GetMovieImagesAsync(603, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(images.Posters);
        }

        [Fact]
        public async Task GetMovieByIdAsync_ForAmelieInEnglish_TitleIsLocalizedNotOriginalTitle()
        {
            SkipIfNotConfigured();

            // Locks in the assumption TmdbMappingExtensions.ToMovieXml/ToMovieXmlArray rely on: TMDB's
            // Title is already localized-with-server-side-fallback for the requested language, while
            // OriginalTitle always stays in the film's native language regardless of the language param.
            // "Amelie" (194) is a well-known case where these differ: OriginalTitle is always the French
            // "Le Fabuleux Destin d'Amélie Poulain", but Title with language=en should be the English
            // release title "Amelie" (or "Amélie"), not the French one.
            var movie = await _fixture.Service.GetMovieByIdAsync(194, "en", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("Le Fabuleux Destin d'Amélie Poulain", movie.OriginalTitle);
            Assert.False(string.IsNullOrWhiteSpace(movie.Title));
            Assert.NotEqual(movie.OriginalTitle, movie.Title);
        }

        [Fact]
        public async Task SearchPersonAsync_FindsKeanuReeves()
        {
            SkipIfNotConfigured();

            var page = await _fixture.Service.SearchPersonAsync("Keanu Reeves", cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(page.Results);
        }

        [Fact]
        public async Task GetPersonByIdAsync_ReturnsKeanuReeves()
        {
            SkipIfNotConfigured();

            var person = await _fixture.Service.GetPersonByIdAsync(6384, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(6384, person.Id);
        }

        [Fact]
        public async Task GetPersonImagesAsync_ReturnsProfilesForKeanuReeves()
        {
            SkipIfNotConfigured();

            var images = await _fixture.Service.GetPersonImagesAsync(6384, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(images.Profiles);
        }
    }
}
