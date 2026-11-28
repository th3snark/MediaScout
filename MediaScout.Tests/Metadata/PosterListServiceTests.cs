using System;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Services;
using Season = MediaScout.MetadataService.TVDB.v4.Model.Season;
using MediaScout.Tests.Support;
using Xunit;

namespace MediaScout.Tests
{
    // The posters / backdrops / banners lookup shared by the Change Image dialogs and the image picker.
    public class PosterListServiceTests
    {
        private static CancellationToken Cancelled()
        {
            CancellationTokenSource cts = new();
            cts.Cancel();
            return cts.Token;
        }

        private static PosterListService Create(ITMDBMetadataService? tmdb = null, ITVDBMetadataService? tvdb = null) =>
            new(tmdb ?? FakeService.Create<ITMDBMetadataService>(), tvdb ?? FakeService.Create<ITVDBMetadataService>());

        private static ITVDBMetadataService TvdbWithSeasons(params int[] seasonNumbers)
        {
            SeriesExtended series = new() { Seasons = [.. Array.ConvertAll(seasonNumbers, n => new Season { Id = n * 10, Number = n })] };
            return FakeService.Create<ITVDBMetadataService>((nameof(ITVDBMetadataService.GetSeriesExtendedByIdAsync), Task.FromResult(series)));
        }

        [Fact]
        public async Task AMovieLookupThatIsCancelled_ReachesTheCaller()
        {
            CancellationToken token = Cancelled();
            ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>((nameof(ITMDBMetadataService.GetMovieImagesAsync), Task.FromCanceled<MovieImages>(token)));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(tmdb).GetMoviePostersAsync("603", backdrop: false, token));
        }

        [Fact]
        public async Task ATvLookupThatIsCancelled_ReachesTheCaller()
        {
            CancellationToken token = Cancelled();
            ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>((nameof(ITVDBMetadataService.GetSeriesExtendedByIdAsync), Task.FromCanceled<SeriesExtended>(token)));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(tvdb: tvdb).GetTvPostersAsync("121361", -1, backdrop: false, token));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create(tvdb: tvdb).GetTvBannersAsync("121361", -1, token));
        }

        [Fact]
        public async Task ASeasonThePostersDoNotListYet_GivesNothing()
        {
            PosterListService service = Create(tvdb: TvdbWithSeasons(1, 2));

            Assert.Null(await service.GetTvPostersAsync("121361", 7, backdrop: false, TestContext.Current.CancellationToken));
            Assert.Null(await service.GetTvPostersAsync("121361", 7, backdrop: true, TestContext.Current.CancellationToken));
            Assert.Null(await service.GetTvBannersAsync("121361", 7, TestContext.Current.CancellationToken));
        }
    }
}
