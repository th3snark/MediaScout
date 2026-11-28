using System.Threading;
using System.Threading.Tasks;
using MediaScout.GUITypes;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    public interface IImagePickerService
    {
        Task<PosterXML[]?> GetMoviePosterArrayAsync(string movieId, bool backdrop, CancellationToken cancellationToken = default);
        Task<PosterXML[]?> GetTvPosterArrayAsync(string tvId, Season? season, bool backdrop, CancellationToken cancellationToken = default);
        Task<PosterXML[]?> GetTvBannerArrayAsync(string tvId, Season? season, CancellationToken cancellationToken = default);

        Task ShowPosterDialogAsync(object item, string id, bool isMovie, Season? season, string filePath, MovieFile? movieFile = null);
        Task ShowBackdropDialogAsync(object item, string id, bool isMovie, Season? season, string? file1, string file2, MovieFile? movieFile = null);
        Task ShowBannerDialogAsync(TVShow tvShow, Season? season, string id, string filePath);
    }
}
