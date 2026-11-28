using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The search dialog opens with what is already known about the item (its year, and its TMDB / TVDB ID), so a search can be made
    // more exact without typing them; the user can clear either before pressing Search.
    public class MetadataSearchPromptPrefillTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutPromptPrefill_" + Guid.NewGuid().ToString("N"));

        public MetadataSearchPromptPrefillTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private sealed record Offer(string? Term, string? Year, string? IdOrSlug);

        /// <summary>A dialog that records what each prompt opened with and answers with the next of <paramref name="answers"/>, then cancels.</summary>
        private static IDialogService Dialogs(List<Offer> offered, params (DecisionType, string?, string?, string?)[] answers)
        {
            int next = 0;
            return FakeService.Create<IDialogService>(
                ("ShowSearchTermPrompt", (Func<object?[], object?>)(args =>
                {
                    // (searchObjectName, term, year, forced, canUserSkip, isMovieSearch, idOrSlug)
                    offered.Add(new Offer((string?)args[1], (string?)args[2], (string?)args[6]));
                    return next < answers.Length ? answers[next++] : (DecisionType.Cancel, null, null, null);
                })),
                ("ShowSearchResultSelection", (DecisionType.Cancel, (object?)null)));
        }

        private static MetadataSearchService Service(IDialogService dialogs) =>
            new(FakeService.Create<ITMDBMetadataService>(), FakeService.Create<ITVDBMetadataService>(), dialogs, new WeakReferenceMessenger());

        [Fact]
        public async Task AMovie_OpensWithTheYearFromItsFolderName()
        {
            List<Offer> offered = [];
            Movie movie = new(_dir, "Heat (1995)", false);

            await Service(Dialogs(offered)).SearchForIdAsync(movie, true, movie.Name!, null, false, true, TestContext.Current.CancellationToken);

            Assert.Equal("1995", Assert.Single(offered).Year);
        }

        [Fact]
        public async Task AMovieWithASavedId_OpensWithThatId()
        {
            List<Offer> offered = [];
            Movie movie = new(_dir, "Heat (1995)", false) { ID = "949" };

            await Service(Dialogs(offered)).SearchForIdAsync(movie, true, movie.Name!, null, false, true, TestContext.Current.CancellationToken);

            Assert.Equal(new Offer("Heat", "1995", "949"), Assert.Single(offered));
        }

        [Fact]
        public async Task ATvShow_OpensWithItsYearAndSavedTvdbId()
        {
            List<Offer> offered = [];
            TVShow show = new(_dir, "The Bridge (2011)", false) { ID = "252019" };

            await Service(Dialogs(offered)).SearchForIdAsync(show, false, show.Name!, null, false, true, TestContext.Current.CancellationToken);

            Offer offer = Assert.Single(offered);
            Assert.Equal("2011", offer.Year);
            Assert.Equal("252019", offer.IdOrSlug);
        }

        [Fact]
        public async Task NothingKnown_LeavesTheYearAndIdEmpty()
        {
            List<Offer> offered = [];
            Movie movie = new(_dir, "Heat", false);

            await Service(Dialogs(offered)).SearchForIdAsync(movie, true, movie.Name!, null, false, true, TestContext.Current.CancellationToken);

            Offer offer = Assert.Single(offered);
            Assert.Null(offer.Year);
            Assert.Null(offer.IdOrSlug);
        }

        [Fact]
        public async Task ASearchThatFindsNothing_AsksAgainWithWhatWasTyped()
        {
            // The fake TMDB finds nothing, so the dialog comes back; it shows the edits, including the cleared ID box.
            List<Offer> offered = [];
            Movie movie = new(_dir, "Heat (1995)", false) { ID = "949" };

            await Service(Dialogs(offered, (DecisionType.Continue, "Heat Wave", "", ""))).SearchForIdAsync(movie, true, movie.Name!, null, false, true, TestContext.Current.CancellationToken);

            Assert.Equal([new Offer("Heat", "1995", "949"), new Offer("Heat Wave", "", "")], offered);
        }
    }
}
