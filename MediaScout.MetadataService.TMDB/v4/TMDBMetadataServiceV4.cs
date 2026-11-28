using MediaScout.MetadataService.TMDB.v4.Model;
using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v4
{
    public class TMDBMetadataServiceV4 : ITMDBMetadataServiceV4
    {
        private readonly HttpClient _client;
        private readonly TMDBMetadataServiceV4Context _context;
        private readonly ILogger<TMDBMetadataServiceV4> _logger;
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public TMDBMetadataServiceV4(HttpClient client, IOptions<TMDBMetadataServiceV4Options> options, TMDBMetadataServiceV4Context context, ILogger<TMDBMetadataServiceV4> logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _ = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        #region IMetadataServiceInformation

        public string Name => "The Movie Database (TMDb) API v4";

        public string Url => "https://developer.themoviedb.org/v4";

        public string Version => "4";

        #endregion

        #region User access token (3-legged auth)

        public bool HasUserAccessToken => !string.IsNullOrEmpty(_context.UserAccessToken);

        public string? UserAccountId => _context.UserAccountId;

        public void SetUserAccessToken(string accessToken, string accountId)
        {
            _context.UserAccessToken = accessToken ?? throw new ArgumentNullException(nameof(accessToken));
            _context.UserAccountId = accountId;
        }

        private string RequireUserAccessToken()
        {
            if (string.IsNullOrEmpty(_context.UserAccessToken))
            {
                throw new InvalidOperationException("No TMDB v4 user access token is set. Complete the auth flow (CreateRequestTokenAsync -> user approval -> CreateAccessTokenAsync) and call SetUserAccessToken(...) before performing list-write operations.");
            }

            return _context.UserAccessToken;
        }

        public async Task<string> CreateRequestTokenAsync(string? redirectTo = null, CancellationToken cancellationToken = default)
        {
            var body = redirectTo != null
               ? new Dictionary<string, object> { ["redirect_to"] = redirectTo }
               : [];

            var result = await SendAsync<RequestTokenResponse>(HttpMethod.Post, "4/auth/request_token", requestBody: body, cancellationToken: cancellationToken);
            return result.RequestToken!;
        }

        public async Task<(string? AccessToken, string? AccountId)> CreateAccessTokenAsync(string requestToken, CancellationToken cancellationToken = default)
        {
            var body = new Dictionary<string, object> { ["request_token"] = requestToken };

            var result = await SendAsync<AccessTokenResponse>(HttpMethod.Post, "4/auth/access_token", requestBody: body, cancellationToken: cancellationToken);
            return (result.AccessToken, result.AccountId);
        }

        public Task DeleteAccessTokenAsync(string accessToken, CancellationToken cancellationToken = default)
        {
            var body = new Dictionary<string, object> { ["access_token"] = accessToken };
            return SendAsync(HttpMethod.Delete, "4/auth/access_token", requestBody: body, cancellationToken: cancellationToken);
        }

        #endregion

        #region Lists (read)

        public Task<TMDBList> GetListDetailsAsync(long listId, string? language = null, int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (language != null) queryParameters.Add("language", language);
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);
            return SendAsync<TMDBList>(HttpMethod.Get, $"4/list/{listId}{queryString}", cancellationToken: cancellationToken);
        }

        public Task<ListItemStatus> GetListItemStatusAsync(long listId, string mediaType, int mediaId, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>
            {
                { "media_type", mediaType },
                { "media_id", mediaId.ToString() },
            };

            var queryString = QueryStringHelper.Build(queryParameters);
            return SendAsync<ListItemStatus>(HttpMethod.Get, $"4/list/{listId}/item_status{queryString}", cancellationToken: cancellationToken);
        }

        public async Task<AccountListsResponse> GetAccountListsAsync(string accountObjectId, int? page = null, CancellationToken cancellationToken = default)
        {
            var queryParameters = new Dictionary<string, string>();
            if (page.HasValue) queryParameters.Add("page", page.Value.ToString());

            var queryString = QueryStringHelper.Build(queryParameters);

            // The account ID identifies the user, so this request is logged as its endpoint
            // and sent without the logging that every other request gets.
            _logger.LogDebug("TMDB v4 {Method} {Path}", HttpMethod.Get, "4/account/{id}/lists");
            var response = await SendUnloggedAsync(HttpMethod.Get, $"4/account/{accountObjectId}/lists{queryString}", cancellationToken: cancellationToken);
            return await ReadJsonAsync<AccountListsResponse>(response, cancellationToken);
        }

        #endregion

        #region Lists (write)

        public async Task<long> CreateListAsync(string name, string? description = null, string? language = null, string? country = null, bool isPublic = true, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();

            var body = new Dictionary<string, object> { ["name"] = name, ["public"] = isPublic };
            if (description != null) body["description"] = description;
            if (language != null) body["iso_639_1"] = language;
            if (country != null) body["iso_3166_1"] = country;

            var result = await SendAsync<CreateListResponse>(HttpMethod.Post, "4/list", bearerToken, body, cancellationToken: cancellationToken);
            return result.Id;
        }

        public Task UpdateListAsync(long listId, string? name = null, string? description = null, bool? isPublic = null, string? sortBy = null, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();

            var body = new Dictionary<string, object>();
            if (name != null) body["name"] = name;
            if (description != null) body["description"] = description;
            if (isPublic.HasValue) body["public"] = isPublic.Value;
            if (sortBy != null) body["sort_by"] = sortBy;

            return SendAsync(HttpMethod.Put, $"4/list/{listId}", bearerToken, body, cancellationToken: cancellationToken);
        }

        public Task DeleteListAsync(long listId, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();
            return SendAsync(HttpMethod.Delete, $"4/list/{listId}", bearerToken, cancellationToken: cancellationToken);
        }

        public async Task<IReadOnlyList<ListItemResult>> AddItemsToListAsync(long listId, IEnumerable<TMDBListItem> items, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();
            var body = new Dictionary<string, object> { ["items"] = items };

            var result = await SendAsync<ListItemsResultResponse>(HttpMethod.Post, $"4/list/{listId}/items", bearerToken, body, cancellationToken: cancellationToken);
            return result.Results!;
        }

        public async Task<IReadOnlyList<ListItemResult>> RemoveItemsFromListAsync(long listId, IEnumerable<TMDBListItem> items, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();
            var body = new Dictionary<string, object> { ["items"] = items };

            var result = await SendAsync<ListItemsResultResponse>(HttpMethod.Delete, $"4/list/{listId}/items", bearerToken, body, cancellationToken: cancellationToken);
            return result.Results!;
        }

        public Task ClearListAsync(long listId, CancellationToken cancellationToken = default)
        {
            var bearerToken = RequireUserAccessToken();
            return SendAsync(HttpMethod.Post, $"4/list/{listId}/clear?confirm=true", bearerToken, cancellationToken: cancellationToken);
        }

        #endregion

        private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? bearerOverride = null, object? requestBody = null, CancellationToken cancellationToken = default)
        {
            _logger.LogDebug("TMDB v4 {Method} {Path}", method, path);
            return SendUnloggedAsync(method, path, bearerOverride, requestBody, cancellationToken);
        }

        // Sends without logging the path: for a path that carries a user identifier, whose caller logs its own line.
        private async Task<HttpResponseMessage> SendUnloggedAsync(HttpMethod method, string path, string? bearerOverride = null, object? requestBody = null, CancellationToken cancellationToken = default)
        {
            var request = new HttpRequestMessage(method, path);

            if (bearerOverride != null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerOverride);
            }

            if (requestBody != null)
            {
                request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, MediaTypeNames.Application.Json);
            }

            var response = await _client.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            return response;
        }

        private async Task<T> SendAsync<T>(HttpMethod method, string path, string? bearerOverride = null, object? requestBody = null, CancellationToken cancellationToken = default)
        {
            var response = await SendAsync(method, path, bearerOverride, requestBody, cancellationToken);
            return await ReadJsonAsync<T>(response, cancellationToken);
        }

        private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            var jsonString = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<T>(jsonString, JsonOptions)!;
        }
    }
}
