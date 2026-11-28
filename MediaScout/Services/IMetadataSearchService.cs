using System.Threading;
using System.Threading.Tasks;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    public interface IMetadataSearchService
    {
        Task<SearchResultsDecision> SearchForIdAsync(object item, bool isMovie, string searchObjectName, string? searchTerm, bool canUserSkip, bool forceEnterSearchTerm, CancellationToken cancellationToken = default);

        Task<TVShowXML> GetTvShowXmlAsync(string seriesId, string? searchTerm = null, CancellationToken cancellationToken = default);

        Task<MovieXML> GetMovieXmlAsync(string movieId, CancellationToken cancellationToken = default);

        Task<EpisodeXML?> GetEpisodeXmlAsync(string seriesId, int seasonNumber, int episodeNumber, CancellationToken cancellationToken = default);
    }
}
