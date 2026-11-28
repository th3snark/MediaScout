using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TVDB.v4.Model;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TVDB.v4
{
    public interface ITVDBMetadataService : IMetadataServiceInformation
    {
        // The upstream API version this build of MediaScout was written/tested against
        // (the existing Version property is TVDB's major API version scheme, not this).
        string BuiltAgainstApiVersion { get; }

        // Live, cached, best-effort check of TVDB's currently published OpenAPI spec version.
        Task<ApiSpecVersionInfo> GetLatestApiSpecVersionAsync(bool forceRefresh = false);

        Task<string> LoginAsync(string apiKey, string pin);

        Task<string> RefreshTokenAsync();

        Task<IEnumerable<SearchResult>> SearchAsync(string? q = null, string? type = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Searches asking for up to <paramref name="limit"/> results in one response. TVDB returns only the first 50 by default,
        /// and ranks titles that equal the query ahead of everything else, so a series known by another name (e.g. "Bron" when
        /// searching "The Bridge") can sit well past the 50th result.
        /// </summary>
        Task<IEnumerable<SearchResult>> SearchAsync(string? q, string? type, int limit, CancellationToken cancellationToken = default);

        /// <summary>
        /// As the limit overload, restricted to series first aired in <paramref name="year"/> (TVDB's <c>year</c> filter; a null or
        /// blank year leaves it out). It is a filter, not a preference: a wrong year hides the series.
        /// </summary>
        Task<IEnumerable<SearchResult>> SearchAsync(string? q, string? type, int limit, string? year, CancellationToken cancellationToken = default);

        Task<Series> GetSeriesByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<SeriesExtended> GetSeriesExtendedByIdAsync(long id, bool forceRefresh = false, bool includeTranslations = false, CancellationToken cancellationToken = default);

        Task<SeriesEpisodes> GetSeriesEpisodesByIdAsync(string tvdbId, string seasonType = "default", bool forceRefresh = false, CancellationToken cancellationToken = default);

        Task<SeriesEpisodes> GetSeriesEpisodesByIdAndLanguageAsync(string tvdbId, string seasonType, string language, int page = 0, CancellationToken cancellationToken = default);

        // Merged/cached counterpart to GetSeriesEpisodesByIdAndLanguageAsync, mirroring how
        // GetSeriesEpisodesByIdAsync relates to a single raw page - walks and merges every page
        // (TheTVDB paginates at 500 episodes/page) instead of returning one page at a time, which is
        // what MediaScout needs for a localized show's full episode list.
        Task<SeriesEpisodes> GetAllSeriesEpisodesByIdAndLanguageAsync(string tvdbId, string seasonType, string language, bool forceRefresh = false, CancellationToken cancellationToken = default);

        Task<Translation> GetEpisodesTranslationByIdAndLanguageAsync(long episodeId, string language = "eng", CancellationToken cancellationToken = default);

        Task<IEnumerable<Episode>> GetEpisodesAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<Episode> GetEpisodeByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<EpisodeExtended> GetEpisodeExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Movie> GetMovieByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<MovieExtended> GetMovieExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Translation> GetMovieTranslationByIdAndLanguageAsync(long movieId, string language = "eng", CancellationToken cancellationToken = default);

        Task<IEnumerable<Movie>> GetMoviesAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<Movie> GetMovieBySlugAsync(string slug, CancellationToken cancellationToken = default);

        Task<IEnumerable<Movie>> GetMoviesFilterAsync(string country, string lang, int? company = null, int? contentRating = null, int? genre = null, string? sort = null, int? status = null, int? year = null, CancellationToken cancellationToken = default);

        Task<IEnumerable<Status>> GetMovieStatusesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<Series>> GetSeriesAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<Series> GetSeriesBySlugAsync(string slug, CancellationToken cancellationToken = default);

        Task<IEnumerable<Series>> GetSeriesFilterAsync(string country, string lang, int? company = null, int? contentRating = null, int? genre = null, string? sort = null, string? sortType = null, int? status = null, int? year = null, CancellationToken cancellationToken = default);

        Task<IEnumerable<Status>> GetSeriesStatusesAsync(CancellationToken cancellationToken = default);

        Task<SeriesExtended> GetSeriesArtworksByIdAsync(long id, string? lang = null, int? type = null, CancellationToken cancellationToken = default);

        Task<Series> GetSeriesNextAiredByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Translation> GetSeriesTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default);

        Task<IEnumerable<Season>> GetSeasonsAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<Season> GetSeasonByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<SeasonExtended> GetSeasonExtendedByIdAsync(long id, bool forceRefresh = false, CancellationToken cancellationToken = default);

        Task<IEnumerable<SeasonType>> GetSeasonTypesAsync(CancellationToken cancellationToken = default);

        Task<Translation> GetSeasonTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default);

        Task<Artwork> GetArtworkByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Artwork> GetArtworkExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<ArtworkStatus>> GetArtworkStatusesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<ArtworkType>> GetArtworkTypesAsync(CancellationToken cancellationToken = default);

        Task<Character> GetCharacterByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<Company>> GetCompaniesAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<IEnumerable<CompanyType>> GetCompanyTypesAsync(CancellationToken cancellationToken = default);

        Task<Company> GetCompanyByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<ContentRating>> GetContentRatingsAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<Country>> GetCountriesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<Gender>> GetGendersAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<Genre>> GetGenresAsync(CancellationToken cancellationToken = default);

        Task<Genre> GetGenreByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<InspirationType>> GetInspirationTypesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<Language>> GetLanguagesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<SourceType>> GetSourceTypesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<AwardBaseRecord>> GetAwardsAsync(CancellationToken cancellationToken = default);

        Task<AwardBaseRecord> GetAwardByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<AwardExtendedRecord> GetAwardExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<AwardCategoryBaseRecord> GetAwardCategoryByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<AwardCategoryExtendedRecord> GetAwardCategoryExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<Model.List>> GetListsAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<Model.List> GetListByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Model.List> GetListBySlugAsync(string slug, CancellationToken cancellationToken = default);

        Task<ListExtended> GetListExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<IEnumerable<Translation>> GetListTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default);

        Task<IEnumerable<PeopleBaseRecord>> GetPeopleAsync(int? page = null, CancellationToken cancellationToken = default);

        Task<PeopleBaseRecord> GetPersonByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<PeopleExtendedRecord> GetPersonExtendedByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Translation> GetPersonTranslationByIdAndLanguageAsync(long id, string language = "eng", CancellationToken cancellationToken = default);

        Task<IEnumerable<PeopleType>> GetPeopleTypesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<SearchByRemoteIdResult>> GetSearchResultsByRemoteIdAsync(string remoteId, CancellationToken cancellationToken = default);

        Task<IEnumerable<EntityType>> GetEntityTypesAsync(CancellationToken cancellationToken = default);

        Task<IEnumerable<EntityUpdate>> GetUpdatesAsync(long since, string? type = null, string? action = null, int? page = null, CancellationToken cancellationToken = default);

        Task<UserInfo> GetUserInfoAsync(CancellationToken cancellationToken = default);

        Task<UserInfo> GetUserInfoByIdAsync(long id, CancellationToken cancellationToken = default);

        Task<Favorites> GetUserFavoritesAsync(CancellationToken cancellationToken = default);

        Task CreateUserFavoriteAsync(FavoriteRecord favorite, CancellationToken cancellationToken = default);
    }
}
