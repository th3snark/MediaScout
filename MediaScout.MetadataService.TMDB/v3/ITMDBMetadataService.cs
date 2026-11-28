using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TMDB.v3.Model;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v3
{
    public interface ITMDBMetadataService : IMetadataServiceInformation
    {
        // The upstream API version this build of MediaScout was written/tested against
        // (the existing Version property is TMDB's major API version scheme, not this).
        string BuiltAgainstApiVersion { get; }

        // Live, cached, best-effort check of TMDB's currently published OpenAPI spec version.
        Task<ApiSpecVersionInfo> GetLatestApiSpecVersionAsync(bool forceRefresh = false);

        Task<Page<MovieSummary>> SearchMovieAsync(string query, int? year = null, string? language = null, bool? includeAdult = null, CancellationToken cancellationToken = default);
        Task<Movie> GetMovieByIdAsync(int id, string? language = null, CancellationToken cancellationToken = default);

        // TMDB's /find: the movies and TV shows that carry an ID from another site. externalSource is TMDB's name for the site:
        // "imdb_id", "tvdb_id", "wikidata_id" and so on.
        Task<FindResults> FindByExternalIdAsync(string externalId, string externalSource, string? language = null, CancellationToken cancellationToken = default);

        Task<Page<TVShowSummary>> SearchTVShowAsync(string query, int? firstAirDateYear = null, string? language = null, bool? includeAdult = null, CancellationToken cancellationToken = default);
        Task<TVShow> GetTVShowByIdAsync(int id, string? language = null, CancellationToken cancellationToken = default);

        Task<Credits> GetMovieCreditsAsync(int movieId, string? language = null, CancellationToken cancellationToken = default);
        Task<AggregateCredits> GetTvAggregateCreditsAsync(int tvId, string? language = null, CancellationToken cancellationToken = default);
        Task<MovieImages> GetMovieImagesAsync(int movieId, CancellationToken cancellationToken = default);
        Task<Page<Person>> SearchPersonAsync(string query, bool? includeAdult = null, CancellationToken cancellationToken = default);
        Task<Person> GetPersonByIdAsync(int personId, string? language = null, CancellationToken cancellationToken = default);
        Task<PersonImages> GetPersonImagesAsync(int personId, CancellationToken cancellationToken = default);
    }
}
