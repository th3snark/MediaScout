using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TVDB.SmokeTests
{
    /// <summary>
    /// Live-API replay of the TVDB v4 call BasicTest/Program.cs used to make.
    /// Skips (rather than fails) when Services:TVDBServiceSettingsV4:ApiKey/Pin aren't
    /// configured via `dotnet user-secrets set` against this project.
    /// </summary>
    public class TVDBv4SmokeTests : IClassFixture<TVDBSmokeTestFixture>
    {
        private readonly TVDBSmokeTestFixture _fixture;

        public TVDBv4SmokeTests(TVDBSmokeTestFixture fixture)
        {
            _fixture = fixture;
        }

        [Fact]
        public async Task GetSeriesByIdAsync_ReturnsGameOfThrones()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            var series = await _fixture.V4.GetSeriesByIdAsync(121361, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(121361, series.Id);
        }

        [Fact]
        public async Task GetMovieBySlugAsync_ReturnsForestGump()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            var movie = await _fixture.V4.GetMovieBySlugAsync("forrest-gump", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(294, movie.Id);
        }

        [Fact]
        public async Task GetSeriesBySlugAsync_ReturnsBronBroen()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Verified live against the real API: TVDB indexes the original Scandinavian series
            // "Bron/Broen" under the slug "the-bridge-2011" and the display name "Bron (2011)" - not
            // "bron-broen"/id 246121 (that id actually belongs to an unrelated French series,
            // "Empreintes criminelles").
            var series = await _fixture.V4.GetSeriesBySlugAsync("the-bridge-2011", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(252019, series.Id);
        }

        [Fact]
        public async Task SearchAsync_ForBron_IncludesTheOriginalBridgeSeries()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Searching the exact English title "The Bridge" does not put series 252019 in TVDB's first
            // 50 results (it is the 118th of 167, behind every series actually titled "The Bridge"), which
            // is all a search returns unless it asks for more - see the limit test below. A term TVDB
            // associates directly with the series ("Bron") puts it first, which is what this test locks in.
            var results = await _fixture.V4.SearchAsync("Bron", "series", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Contains(results, r => r.TvdbId == "252019");
        }

        [Fact]
        public async Task SearchAsync_ForTheBridge_NeedsALimitAbove50ToReachBron()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Verified live on 15-Nov-2026: 167 results, Bron (2011) among them at position 118. The default
            // page of 50 never reaches it; asking for 200 returns the lot. The assertions on the default page
            // document the cause; if TVDB ever ranks it into the first 50, only that line needs relaxing.
            var firstPage = await _fixture.V4.SearchAsync("The Bridge", "series", cancellationToken: TestContext.Current.CancellationToken);
            var withLimit = await _fixture.V4.SearchAsync("The Bridge", "series", 200, TestContext.Current.CancellationToken);

            Assert.True(firstPage.Count() <= 50);
            Assert.DoesNotContain(firstPage, r => r.TvdbId == "252019");
            Assert.Contains(withLimit, r => r.TvdbId == "252019");
        }

        [Fact]
        public async Task SearchAsync_ForTheBridgeInItsYear_ReturnsBron_ButNotInAWrongYear()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Verified live on 15-Nov-2026: TVDB's year is a hard filter. 2011 returns a handful of results with Bron
            // among them; 1999 returns none of the Bridge series. A wrong year therefore hides the show, which is why
            // MediaScout falls back to a search without the year when nothing in the filtered results matches.
            var inYear = await _fixture.V4.SearchAsync("The Bridge", "series", 200, "2011", TestContext.Current.CancellationToken);
            var wrongYear = await _fixture.V4.SearchAsync("The Bridge", "series", 200, "1999", TestContext.Current.CancellationToken);

            Assert.Contains(inYear, r => r.TvdbId == "252019");
            Assert.DoesNotContain(wrongYear, r => r.TvdbId == "252019");
        }

        [Fact]
        public async Task SearchAsync_ForBron_BundlesEnglishNameAndOverviewTranslations()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Locks in the key format MediaScout.MetadataMapping.TvdbMappingExtensions relies on
            // for SearchResult.Translations/Overviews: TVDB's own 3-letter code ("eng"), not the plain
            // 2-letter ISO code ("en") - confirmed live against the real /v4/search response for Bron.
            var results = await _fixture.V4.SearchAsync("Bron", "series", cancellationToken: TestContext.Current.CancellationToken);
            var bron = results.Single(r => r.TvdbId == "252019");

            Assert.NotNull(bron.Translations);
            Assert.True(bron.Translations.ContainsKey("eng"));
            Assert.False(string.IsNullOrWhiteSpace(bron.Translations["eng"]));

            Assert.NotNull(bron.Overviews);
            Assert.True(bron.Overviews.ContainsKey("eng"));
            Assert.False(string.IsNullOrWhiteSpace(bron.Overviews["eng"]));
        }

        [Fact]
        public async Task GetSeriesExtendedByIdAsync_WithIncludeTranslations_BundlesEnglishTranslationForBron()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Locks in that TVDB's meta=translations query param actually populates
            // SeriesExtended.Translations.NameTranslations/OverviewTranslations with an "eng" entry -
            // the mechanism GetSeriesTranslationOrDefaultAsync relies on to avoid a second HTTP call.
            var series = await _fixture.V4.GetSeriesExtendedByIdAsync(252019, includeTranslations: true, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(series.Translations);
            var englishName = series.Translations.NameTranslations?.FirstOrDefault(t => t.Language == "eng");
            Assert.NotNull(englishName);
            Assert.False(string.IsNullOrWhiteSpace(englishName!.Name));

            var englishOverview = series.Translations.OverviewTranslations?.FirstOrDefault(t => t.Language == "eng");
            Assert.NotNull(englishOverview);
            Assert.False(string.IsNullOrWhiteSpace(englishOverview!.Overview));
        }

        [Fact]
        public async Task GetAllSeriesEpisodesByIdAndLanguageAsync_ForBronInEnglish_SucceedsAndReturnsEpisodes()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Locks in that the per-language episode endpoint doesn't 404 for "eng" (TvdbMappingExtensions.
            // GetLocalizedSeriesEpisodesAsync now always calls this endpoint, with no more "eng" skip
            // branch) and that it returns usable episode data rather than an empty/error payload.
            var seriesEpisodes = await _fixture.V4.GetAllSeriesEpisodesByIdAndLanguageAsync("252019", "default", "eng", cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotNull(seriesEpisodes.Episodes);
            Assert.NotEmpty(seriesEpisodes.Episodes);
            Assert.All(seriesEpisodes.Episodes, ep => Assert.False(string.IsNullOrWhiteSpace(ep.Name)));
        }

        [Fact]
        public async Task GetSeriesEpisodesByIdAsync_ForRedDwarf_EpisodeImagesAreAbsoluteUrls()
        {
            if (!_fixture.HasV4ApiKey)
            {
                Assert.Skip("Services:TVDBServiceSettingsV4:ApiKey/Pin are not configured in user secrets.");
            }

            // Locks in a real TVDB quirk: unlike Artwork.Image (series/season extended endpoints,
            // already fully-qualified), the plain Episode.Image field on /v4/series/{id}/episodes/*
            // comes back host-relative (e.g. "/banners/episodes/71326/42357.jpg") - confirmed live for
            // Red Dwarf (id 71326). TVDBMetadataService.CompleteImagePath must rewrite it to an
            // absolute URL, or ImageDownloadHelper's BaseAddress-less HttpClient throws
            // "An invalid request URI was provided." when downloading the episode thumbnail.
            var seriesEpisodes = await _fixture.V4.GetSeriesEpisodesByIdAsync("71326", cancellationToken: TestContext.Current.CancellationToken);
            var episodeWithImage = seriesEpisodes.Episodes!.First(ep => !string.IsNullOrEmpty(ep.Image));

            Assert.StartsWith("https://artworks.thetvdb.com/", episodeWithImage.Image);
        }
    }
}
