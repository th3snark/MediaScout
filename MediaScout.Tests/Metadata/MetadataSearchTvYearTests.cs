using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using TvdbModel = MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The year typed in the search dialog. TVDB treats it as a hard filter, so a wrong year would hide the show; the search uses it
    // only while something in the filtered results matches the term, and otherwise searches again without it.
    public class MetadataSearchTvYearTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutSearchYear_" + Guid.NewGuid().ToString("N"));

        public MetadataSearchTvYearTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private static TvdbModel.SearchResult Series(string id, string name, params string[] aliases) =>
            new() { Type = "series", TvdbId = id, Name = name, Aliases = aliases };

        /// <summary>Runs the TV search for "The Bridge" with the typed year; <paramref name="answer"/> says what TVDB returns for a given year (null = no filter).</summary>
        private async Task<List<(string? Year, int Limit)>> SearchAsync(string? typedYear, Func<string?, TvdbModel.SearchResult[]> answer)
        {
            List<(string? Year, int Limit)> calls = [];
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>(("SearchAsync", (Func<object?[], object?>)(args =>
            {
                // (q, type, limit, year, ct) for the year overload; (q, type, limit, ct) for the plain limit one.
                string? year = args.Length == 5 ? (string?)args[3] : null;
                calls.Add((year, (int)args[2]!));
                return Task.FromResult<IEnumerable<TvdbModel.SearchResult>>(answer(year));
            })));
            IDialogService dialogs = FakeService.Create<IDialogService>(
                ("ShowSearchTermPrompt", (DecisionType.Continue, (string?)"The Bridge", typedYear, (string?)null)),
                ("ShowSearchResultSelection", (DecisionType.Cancel, (object?)null)));
            MetadataSearchService service = new(FakeService.Create<ITMDBMetadataService>(), tvdb, dialogs, new WeakReferenceMessenger());

            await service.SearchForIdAsync(new TVShow(_dir, "The Bridge", false), false, "The Bridge", null, false, true, TestContext.Current.CancellationToken);

            return calls;
        }

        [Fact]
        public async Task AYearThatFindsTheShow_IsUsedAndNothingElseIsAsked()
        {
            List<(string? Year, int Limit)> calls = await SearchAsync("2011", year => year == "2011" ? [Series("252019", "Bron (2011)", "The Bridge (2011)")] : []);

            Assert.Equal([("2011", MetadataSearchService.TvSearchResultLimit)], calls);
        }

        [Fact]
        public async Task AWrongYear_FallsBackToASearchWithoutIt()
        {
            // 1999 returns TVDB's fuzzy leftovers, none of which is called "The Bridge".
            List<(string? Year, int Limit)> calls = await SearchAsync("1999", year => year == "1999" ? [Series("1", "Bridezilla")] : [Series("252019", "Bron (2011)", "The Bridge-Bron")]);

            Assert.Equal([("1999", MetadataSearchService.TvSearchResultLimit), (null, MetadataSearchService.TvSearchResultLimit)], calls);
        }

        [Fact]
        public async Task AYearThatReturnsNothing_FallsBackToASearchWithoutIt()
        {
            List<(string? Year, int Limit)> calls = await SearchAsync("1999", year => year == "1999" ? [] : [Series("252019", "Bron (2011)", "The Bridge-Bron")]);

            Assert.Equal(2, calls.Count);
            Assert.Equal("1999", calls[0].Year);
            Assert.Null(calls[1].Year);
        }

        [Fact]
        public async Task AMatchThroughAnAlias_CountsAsFindingTheShowForThatYear()
        {
            // Bron is filed as "Bron (2011)"; only its English translation, which TVDB lists as an alias, says "The Bridge (2011)".
            List<(string? Year, int Limit)> calls = await SearchAsync("2011", _ => [Series("252019", "Bron (2011)", "The Bridge (2011)")]);

            Assert.Single(calls);
        }

        [Fact]
        public async Task ResultsThatOnlyContainTheTerm_DoNotCountAsFindingTheShow()
        {
            // "The Bridge Killers" is not "The Bridge": in a wrong year these look-alikes would otherwise hide the real show.
            List<(string? Year, int Limit)> calls = await SearchAsync("1999", year => year == "1999" ? [Series("1", "The Bridge Killers")] : [Series("252019", "Bron (2011)", "The Bridge (2011)")]);

            Assert.Equal(2, calls.Count);
            Assert.Null(calls[1].Year);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("abc")]
        [InlineData("99")]
        [InlineData("20111")]
        [InlineData("-201")]
        public async Task ABlankOrUnusableYear_SearchesOnceWithoutIt(string? typedYear)
        {
            List<(string? Year, int Limit)> calls = await SearchAsync(typedYear, _ => [Series("252019", "Bron (2011)", "The Bridge-Bron")]);

            Assert.Equal([(null, MetadataSearchService.TvSearchResultLimit)], calls);
        }

        [Theory]
        [InlineData("2011", "2011")]
        [InlineData(" 2011 ", "2011")]
        [InlineData("1999", "1999")]
        [InlineData("20x1", null)]
        [InlineData(null, null)]
        public void NormalizeSearchYear_KeepsOnlyAFourDigitYear(string? typed, string? expected) =>
            Assert.Equal(expected, MetadataSearchService.NormalizeSearchYear(typed));
    }
}
