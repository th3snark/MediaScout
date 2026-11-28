using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.GUITypes;
using MediaScout.MetadataService.TMDB.v3;
using TmdbModel = MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataService.TVDB.v4;
using TvdbModel = MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Services;
using MediaScout.Tests.Support;
using Xunit;

#pragma warning disable xUnit1051 // the token under test is the cancelled one, not the test run's

namespace MediaScout.Tests
{
    // Cancel must abort a metadata call that is in flight. The search methods turn an ordinary failure into "no
    // results" (and then prompt for a new search term), so a cancelled request has to get past that and reach the caller.
    public class MetadataSearchCancellationTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "MediaScoutSearchCancel_" + Guid.NewGuid().ToString("N"));

        public MetadataSearchCancellationTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }

        private static CancellationToken Cancelled()
        {
            CancellationTokenSource cts = new();
            cts.Cancel();
            return cts.Token;
        }

        // A dialog that would hold the run up (or loop) if the search wrongly fell back to prompting.
        private static IDialogService CancellingDialogs() =>
            FakeService.Create<IDialogService>(("ShowSearchTermPrompt", (DecisionType.Cancel, (string?)null, (string?)null, (string?)null)));

        [Fact]
        public async Task SearchForIdAsync_ForAMovie_LetsACancelledSearchReachTheCaller()
        {
            CancellationToken token = Cancelled();
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("SearchMovieAsync", Task.FromCanceled<TmdbModel.Page<TmdbModel.MovieSummary>>(token)));
            MetadataSearchService service = new(tmdb, FakeService.Create<ITVDBMetadataService>(), CancellingDialogs(), new WeakReferenceMessenger());
            Movie movie = new(_dir, "Heat", false);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.SearchForIdAsync(movie, true, "Heat", null, false, false, token).WaitAsync(TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public async Task SearchForIdAsync_ForATVShow_LetsACancelledSearchReachTheCaller()
        {
            CancellationToken token = Cancelled();
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>(("SearchAsync", Task.FromCanceled<IEnumerable<TvdbModel.SearchResult>>(token)));
            MetadataSearchService service = new(FakeService.Create<ITMDBMetadataService>(), tvdb, CancellingDialogs(), new WeakReferenceMessenger());
            TVShow show = new(_dir, "The Bridge", false);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.SearchForIdAsync(show, false, "The Bridge", null, false, false, token).WaitAsync(TimeSpan.FromSeconds(10)));
        }

        [Fact]
        public async Task GetMovieXmlAsync_LetsACancelledFetchReachTheCaller()
        {
            CancellationToken token = Cancelled();
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>(("GetMovieByIdAsync", Task.FromCanceled<TmdbModel.Movie>(token)));
            MetadataSearchService service = new(tmdb, FakeService.Create<ITVDBMetadataService>(), CancellingDialogs(), new WeakReferenceMessenger());

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                service.GetMovieXmlAsync("949", token).WaitAsync(TimeSpan.FromSeconds(10)));
        }
    }
}
