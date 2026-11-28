using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;
using TmdbModel = MediaScout.MetadataService.TMDB.v3.Model;
using TvdbModel = MediaScout.MetadataService.TVDB.v4.Model;

namespace MediaScout.Tests
{
    // An ID tag in a folder or file name ("{tmdb-603}", "[tvdbid-81189]") is the user's own choice of match, as Kodi, Plex, Jellyfin
    // and Emby read it: used once the site confirms it, without a search or a question, and left out of any search term.
    public sealed class ProviderIdTagsTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutIdTags_" + Guid.NewGuid().ToString("N"));

        public ProviderIdTagsTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        [Theory]
        [InlineData("The Matrix (1999) {tmdb-603}", "tmdb", "603")]
        [InlineData("The Matrix (1999) [tmdbid-603]", "tmdb", "603")]
        [InlineData("The Matrix (1999) [tmdbid=603]", "tmdb", "603")]
        [InlineData("The Matrix (1999) {tmdb=603}", "tmdb", "603")]
        [InlineData("The Matrix (1999) {imdb-tt0133093}", "imdb", "tt0133093")]
        [InlineData("The Matrix (1999) [imdbid-tt0133093]", "imdb", "tt0133093")]
        [InlineData("Breaking Bad (2008) {tvdb-81189}", "tvdb", "81189")]
        [InlineData("Breaking Bad (2008) [TVDBID-81189]", "tvdb", "81189")]
        public void AnIdTag_IsFound_InEveryDocumentedForm(string name, string source, string value) =>
            Assert.Equal([new ProviderId(source, value)], ProviderIdTags.Find(name));

        [Theory]
        [InlineData("The Matrix (1999)")]
        [InlineData("The Matrix (1999) {imdb-0133093}")]   // an IMDb ID always starts with "tt"
        [InlineData("The Matrix (1999) {tmdb-tt0133093}")] // and nothing else does
        [InlineData("The Matrix (1999) {edition-Final Cut}")]
        [InlineData("The Matrix (1999) [1080p]")]
        public void ANameWithoutAnIdTag_HasNone(string name) =>
            Assert.Empty(ProviderIdTags.Find(name));

        [Fact]
        public void SeveralNames_AreReadInOrder_WithoutRepeats() =>
            Assert.Equal(
                [new ProviderId("tmdb", "603"), new ProviderId("imdb", "tt0133093")],
                ProviderIdTags.Find("The Matrix {tmdb-603}", null, "The Matrix [tmdbid-603] {imdb-tt0133093}"));

        [Theory]
        [InlineData("The Matrix (1999) {tmdb-603}", "The Matrix")]
        [InlineData("The Matrix (1999) [imdbid-tt0133093]", "The Matrix")]
        [InlineData("Breaking Bad [tvdbid=81189]", "Breaking Bad")]
        public void TheSearchTerm_LeavesTheIdTagOut(string name, string expected) =>
            Assert.Equal(expected, SearchTermHelper.GetSearchTerm(name));

        [Fact]
        public void TagsFor_GivesBothForms_OrNothingWithoutAnId()
        {
            Assert.Equal(("{tmdb-603}", "[tmdbid-603]"), ProviderIdTags.TagsFor("tmdb", "603"));
            Assert.Equal((string.Empty, string.Empty), ProviderIdTags.TagsFor("tvdb", null));
        }

        // A tag's digits are not a year: "{tmdb-12445}" must not give 1244.
        [Theory]
        [InlineData("Harry Potter (2011) {tmdb-12445}", "2011")]
        [InlineData("Harry Potter {tmdb-12445}", null)]
        public void TheYearInAName_IgnoresIdTags(string folderName, string? expected)
        {
            Assert.Equal(expected, new Movie(_dir, folderName, false).GetYearFromFolder());
        }

        // Rename keeps the tag when the format asks for it: {7}/{8} for a movie's TMDB ID, {2}/{3} for a show's TheTVDB ID.
        [Theory]
        [InlineData("{0} ({1}) {7}", "The Matrix (1999) {tmdb-603}")]
        [InlineData("{0} ({1}) {8}", "The Matrix (1999) [tmdbid-603]")]
        [InlineData("{0} ({1})", "The Matrix (1999)")]
        public async Task AMovieFolderFormat_CanCarryTheTmdbTag(string folderFormat, string expectedFolder)
        {
            using ScoutHarness lib = new();
            lib.File(@"Matrix\Matrix.mkv");
            var scout = lib.CreateMovieScout(ScoutHarness.MovieOptions(o => o.MovieFolderNameFormat = folderFormat), new Models.XML.MovieXML { ID = "603", Title = "The Matrix", Year = "1999" });

            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, "Matrix"));
            Assert.Equal([expectedFolder], lib.Directories());

            // Processing again leaves it where it is.
            await scout.ProcessMovieDirectory(Path.Combine(lib.Root, expectedFolder));
            Assert.Equal([expectedFolder], lib.Directories());
        }

        [Fact]
        public async Task AShowFolderFormat_CanCarryTheTvdbTag()
        {
            using ScoutHarness lib = new();
            lib.File(@"Breaking Bad\Season 1\Breaking.Bad.S01E01.mkv");
            var show = ScoutHarness.Show("81189", "Breaking Bad", "2008-01-20", (1, 1, "Pilot", "2008-01-20"));
            var scout = lib.CreateTvScout(ScoutHarness.TvOptions(o => o.TVFolderNameFormat = "{0} ({1}) {3}"), show);

            await scout.ProcessDirectory(Path.Combine(lib.Root, "Breaking Bad"));

            Assert.Equal(["Breaking Bad (2008) [tvdbid-81189]"], lib.Directories());
        }

        [Fact]
        public void TheSettingsPreview_ShowsTheTags()
        {
            NamingPreviewSample sample = new() { Title = "The Matrix", Year = "1999", Id = "603" };

            Assert.Equal("The Matrix (1999) {tmdb-603}", sample.PreviewMovieFolder("{0} ({1}) {7}"));
            Assert.Equal("The Matrix (1999) [tvdbid-603]", sample.PreviewTvFolder("{0} ({1}) {3}"));
            Assert.Equal("The Matrix (1999)", new NamingPreviewSample { Title = "The Matrix", Year = "1999" }.PreviewMovieFolder("{0} ({1}) {7}"));
        }

        // What the search did: which site lookups were made, and whether it fell back to asking for a search term.
        private sealed class Calls
        {
            public List<string> Lookups { get; } = [];

            public bool Prompted { get; set; }
        }

        private IDialogService Dialogs(Calls calls) => FakeService.Create<IDialogService>(
            ("ShowSearchTermPrompt", (Func<object?[], object?>)(_ =>
            {
                calls.Prompted = true;
                return (DecisionType.Cancel, (string?)null, (string?)null, (string?)null);
            })),
            ("ShowSearchResultSelection", (DecisionType.Cancel, (object?)null)));

        private async Task<SearchResultsDecision> MovieAsync(string folderName, Calls calls, Func<int, TmdbModel.Movie>? movieById = null, Func<string, TmdbModel.FindResults>? findByImdb = null)
        {
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(
                ("GetMovieByIdAsync", (Func<object?[], object?>)(args =>
                {
                    calls.Lookups.Add("tmdb:" + args[0]);
                    return Task.FromResult((movieById ?? (id => new TmdbModel.Movie { Id = id, Title = "The Matrix" }))((int)args[0]!));
                })),
                ("FindByExternalIdAsync", (Func<object?[], object?>)(args =>
                {
                    calls.Lookups.Add("find:" + args[0]);
                    return Task.FromResult((findByImdb ?? (_ => new TmdbModel.FindResults()))((string)args[0]!));
                })),
                ("SearchMovieAsync", (Func<object?[], object?>)(_ =>
                {
                    calls.Lookups.Add("search");
                    return Task.FromResult(new TmdbModel.Page<TmdbModel.MovieSummary> { Results = [] });
                })));
            MetadataSearchService service = new(tmdb, FakeService.Create<ITVDBMetadataService>(), Dialogs(calls), new WeakReferenceMessenger());
            return await service.SearchForIdAsync(new Movie(_dir, folderName, false), true, folderName, null, false, true, TestContext.Current.CancellationToken);
        }

        private async Task<SearchResultsDecision> ShowAsync(string folderName, Calls calls, Func<string, TvdbModel.SearchByRemoteIdResult[]>? byRemoteId = null)
        {
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>(
                ("GetSeriesByIdAsync", (Func<object?[], object?>)(args =>
                {
                    calls.Lookups.Add("tvdb:" + args[0]);
                    return Task.FromResult(new TvdbModel.Series { Id = (long)args[0]!, Name = "Breaking Bad" });
                })),
                ("GetSearchResultsByRemoteIdAsync", (Func<object?[], object?>)(args =>
                {
                    calls.Lookups.Add("remote:" + args[0]);
                    return Task.FromResult<IEnumerable<TvdbModel.SearchByRemoteIdResult>>((byRemoteId ?? (_ => []))((string)args[0]!));
                })),
                ("SearchAsync", (Func<object?[], object?>)(_ =>
                {
                    calls.Lookups.Add("search");
                    return Task.FromResult<IEnumerable<TvdbModel.SearchResult>>([]);
                })));
            MetadataSearchService service = new(FakeService.Create<ITMDBMetadataService>(), tvdb, Dialogs(calls), new WeakReferenceMessenger());
            return await service.SearchForIdAsync(new TVShow(_dir, folderName, false), false, folderName, null, false, true, TestContext.Current.CancellationToken);
        }

        private static TvdbModel.SearchByRemoteIdResult Series(long id, string name) => new() { Series = new TvdbModel.Series { Id = id, Name = name } };

        [Fact]
        public async Task AMovieFolderWithATmdbTag_IsMatchedToThatId_WithoutASearchOrAQuestion()
        {
            Calls calls = new();

            SearchResultsDecision decision = await MovieAsync("The Matrix (1999) {tmdb-603}", calls);

            Assert.Equal(DecisionType.Continue, decision.Decision);
            Assert.Equal("603", decision.SelectedID);
            Assert.Equal("The Matrix", decision.SelectedName);
            Assert.Equal(["tmdb:603"], calls.Lookups);
            Assert.False(calls.Prompted);
        }

        [Fact]
        public async Task AMovieTagTheSiteDoesNotKnow_FallsBackToTheUsualSearch()
        {
            Calls calls = new();

            SearchResultsDecision decision = await MovieAsync("The Matrix (1999) {tmdb-999999999}", calls, _ => throw new InvalidOperationException("404"));

            Assert.Null(decision.SelectedID);
            Assert.True(calls.Prompted);
        }

        [Fact]
        public async Task AMovieImdbTag_IsLookedUpWithTmdbFind()
        {
            Calls calls = new();

            SearchResultsDecision decision = await MovieAsync("The Matrix (1999) {imdb-tt0133093}", calls,
                findByImdb: id => new TmdbModel.FindResults { MovieResults = id == "tt0133093" ? [new TmdbModel.MovieSummary { Id = 603, Title = "The Matrix" }] : [] });

            Assert.Equal(("603", "The Matrix"), (decision.SelectedID, decision.SelectedName));
            Assert.Equal(["find:tt0133093"], calls.Lookups);
            Assert.False(calls.Prompted);
        }

        [Fact]
        public async Task AMovieImdbTagTmdbDoesNotKnow_FallsBackToTheUsualSearch()
        {
            Calls calls = new();

            SearchResultsDecision decision = await MovieAsync("The Matrix (1999) {imdb-tt0133093}", calls);

            Assert.Null(decision.SelectedID);
            Assert.True(calls.Prompted);
        }

        [Fact]
        public async Task AShowFolderWithATvdbTag_IsMatchedToThatId_WithoutASearchOrAQuestion()
        {
            Calls calls = new();

            SearchResultsDecision decision = await ShowAsync("Breaking Bad (2008) [tvdbid-81189]", calls);

            Assert.Equal(("81189", "Breaking Bad"), (decision.SelectedID, decision.SelectedName));
            Assert.Equal(["tvdb:81189"], calls.Lookups);
            Assert.False(calls.Prompted);
        }

        [Fact]
        public async Task AShowFolderWithAnImdbTag_IsLookedUpThroughTheTvdb()
        {
            Calls calls = new();

            SearchResultsDecision decision = await ShowAsync("Breaking Bad {imdb-tt0903747}", calls, id => id == "tt0903747" ? [Series(81189, "Breaking Bad")] : []);

            Assert.Equal("81189", decision.SelectedID);
            Assert.Equal(["remote:tt0903747"], calls.Lookups);
            Assert.False(calls.Prompted);
        }

        [Fact]
        public async Task ARemoteIdThatMatchesSeveralShows_IsNotTrusted()
        {
            Calls calls = new();

            SearchResultsDecision decision = await ShowAsync("Breaking Bad {tmdb-1396}", calls, _ => [Series(81189, "Breaking Bad"), Series(5, "Something Else")]);

            Assert.Null(decision.SelectedID);
            Assert.True(calls.Prompted);
        }
    }
}
