using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediaScout.Helpers;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    /// <summary>
    /// The posters, backdrops and banners a movie, show or season offers online, as the Change Poster / Backdrop / Banner dialogs and
    /// the image picker list them. One lookup shared by all of them, each of which passes its own token so closing a dialog stops it.
    /// </summary>
    public interface IPosterListService
    {
        Task<PosterXML[]?> GetMoviePostersAsync(string movieId, bool backdrop, CancellationToken cancellationToken = default);

        /// <param name="seasonNumber">The season, or -1 for the show itself.</param>
        Task<PosterXML[]?> GetTvPostersAsync(string tvId, int seasonNumber, bool backdrop, CancellationToken cancellationToken = default);

        /// <param name="seasonNumber">The season, or -1 for the show itself.</param>
        Task<PosterXML[]?> GetTvBannersAsync(string tvId, int seasonNumber, CancellationToken cancellationToken = default);
    }

    public sealed class PosterListService : IPosterListService
    {
        private readonly ITMDBMetadataService _tmdbService;
        private readonly ITVDBMetadataService _tvdbService;

        public PosterListService(ITMDBMetadataService tmdbService, ITVDBMetadataService tvdbService)
        {
            _tmdbService = tmdbService;
            _tvdbService = tvdbService;
        }

        public async Task<PosterXML[]?> GetMoviePostersAsync(string movieId, bool backdrop, CancellationToken cancellationToken = default)
        {
            var images = await _tmdbService.GetMovieImagesAsync(int.Parse(movieId), cancellationToken);
            return images.ToPosterArray(backdrop, LanguageHelper.GetLanguageAbbreviation());
        }

        public async Task<PosterXML[]?> GetTvPostersAsync(string tvId, int seasonNumber, bool backdrop, CancellationToken cancellationToken = default)
        {
            var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(tvId), cancellationToken: cancellationToken);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);

            if (seasonNumber == -1)
            {
                return backdrop ? series.ToSeriesBackdropArray(tvdbLanguage) : series.ToSeriesPosterArray(tvdbLanguage);
            }

            var seasonEntity = series.Seasons?.FirstOrDefault(s => s.Number == seasonNumber);
            if (seasonEntity == null)
            {
                return null;
            }

            var seasonExtended = await _tvdbService.GetSeasonExtendedByIdAsync(seasonEntity.Id, cancellationToken: cancellationToken);
            return backdrop ? seasonExtended.ToSeasonBackdropArray(tvdbLanguage) : seasonExtended.ToSeasonPosterArray(tvdbLanguage);
        }

        public async Task<PosterXML[]?> GetTvBannersAsync(string tvId, int seasonNumber, CancellationToken cancellationToken = default)
        {
            var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(tvId), cancellationToken: cancellationToken);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, LanguageHelper.GetLanguageAbbreviation(), cancellationToken);

            if (seasonNumber == -1)
            {
                return series.ToSeriesBannerArray(tvdbLanguage);
            }

            var seasonEntity = series.Seasons?.FirstOrDefault(s => s.Number == seasonNumber);
            if (seasonEntity == null)
            {
                return null;
            }

            var seasonExtended = await _tvdbService.GetSeasonExtendedByIdAsync(seasonEntity.Id, cancellationToken: cancellationToken);
            return seasonExtended.ToSeasonBannerArray(tvdbLanguage);
        }
    }
}
