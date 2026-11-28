using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TMDB.v4.Model;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v4
{
    public interface ITMDBMetadataServiceV4 : IMetadataServiceInformation
    {
        // --- v4 user auth (3-legged): create a request token, have the user approve it in a
        // browser (https://www.themoviedb.org/auth/access?request_token=...), then exchange it
        // for a user access token. This library does not drive the browser step or persist the
        // resulting token across app restarts - a consumer calls SetUserAccessToken(...) with the
        // result (or a token it restored from wherever it persisted one previously).
        Task<string> CreateRequestTokenAsync(string? redirectTo = null, CancellationToken cancellationToken = default);
        Task<(string? AccessToken, string? AccountId)> CreateAccessTokenAsync(string requestToken, CancellationToken cancellationToken = default);
        Task DeleteAccessTokenAsync(string accessToken, CancellationToken cancellationToken = default);

        void SetUserAccessToken(string accessToken, string accountId);
        bool HasUserAccessToken { get; }
        string? UserAccountId { get; }

        // --- Lists (read) - authenticated with the same static token v3 uses ---
        Task<TMDBList> GetListDetailsAsync(long listId, string? language = null, int? page = null, CancellationToken cancellationToken = default);
        Task<ListItemStatus> GetListItemStatusAsync(long listId, string mediaType, int mediaId, CancellationToken cancellationToken = default);
        Task<AccountListsResponse> GetAccountListsAsync(string accountObjectId, int? page = null, CancellationToken cancellationToken = default);

        // --- Lists (write) - require SetUserAccessToken(...) to have been called first ---
        Task<long> CreateListAsync(string name, string? description = null, string? language = null, string? country = null, bool isPublic = true, CancellationToken cancellationToken = default);
        Task UpdateListAsync(long listId, string? name = null, string? description = null, bool? isPublic = null, string? sortBy = null, CancellationToken cancellationToken = default);
        Task DeleteListAsync(long listId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ListItemResult>> AddItemsToListAsync(long listId, IEnumerable<TMDBListItem> items, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ListItemResult>> RemoveItemsFromListAsync(long listId, IEnumerable<TMDBListItem> items, CancellationToken cancellationToken = default);
        Task ClearListAsync(long listId, CancellationToken cancellationToken = default);
    }
}
