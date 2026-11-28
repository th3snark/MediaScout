using MediaScout.MetadataService.TMDB.v4;
using MediaScout.MetadataService.TMDB.v4.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.TMDB.Tests.V4
{
    public class TMDBMetadataServiceV4Tests
    {
        private static HttpResponseMessage JsonResponse(string json) =>
           new(HttpStatusCode.OK)
           {
               Content = new StringContent(json, Encoding.UTF8, "application/json"),
           };

        private static (TMDBMetadataServiceV4 Service, StubHttpMessageHandler Handler) CreateService(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            var handler = new StubHttpMessageHandler(responder);
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb-v4.test/") };
            var options = Options.Create(new TMDBMetadataServiceV4Options());
            var context = new TMDBMetadataServiceV4Context();

            var service = new TMDBMetadataServiceV4(client, options, context, NullLogger<TMDBMetadataServiceV4>.Instance);
            return (service, handler);
        }

        [Fact]
        public async Task GetListDetailsAsync_Success_ParsesListAndItems()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""
            {
                "id": 8503455,
                "name": "My List",
                "description": "desc",
                "average_rating": 7.5,
                "item_count": 1,
                "iso_639_1": "en",
                "iso_3166_1": "US",
                "public": true,
                "page": 1,
                "total_pages": 1,
                "total_results": 1,
                "results": [ { "id": 550, "media_type": "movie", "title": "Fight Club" } ]
            }
            """));

            var result = await service.GetListDetailsAsync(8503455, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(8503455, result.Id);
            Assert.Equal("My List", result.Name);
            Assert.Single(result.Results);
            Assert.Equal("Fight Club", result.Results[0].Title);
            Assert.Single(handler.Requests);
            Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
            Assert.Null(handler.Requests[0].Headers.Authorization);
        }

        [Fact]
        public async Task GetListItemStatusAsync_Success()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"id":1,"media_id":550,"media_type":"movie","success":true}"""));

            var result = await service.GetListItemStatusAsync(1, "movie", 550, cancellationToken: TestContext.Current.CancellationToken);

            Assert.True(result.Success);
            Assert.Equal(550, result.MediaId);
            Assert.Contains("media_id=550", handler.Requests[0].RequestUri!.Query);
            Assert.Contains("media_type=movie", handler.Requests[0].RequestUri!.Query);
        }

        [Fact]
        public async Task GetAccountListsAsync_Success()
        {
            var (service, _) = CreateService(_ => JsonResponse("""
            { "page": 1, "total_pages": 1, "total_results": 1, "results": [ { "id": 1, "name": "Faves" } ] }
            """));

            var result = await service.GetAccountListsAsync("abc123", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(1, result.TotalResults);
            Assert.Equal("Faves", result.Results[0].Name);
        }

        [Fact]
        public async Task GetAccountListsAsync_LogsEndpointWithoutAccountId()
        {
            var handler = new StubHttpMessageHandler(_ => JsonResponse("""{ "page": 1, "total_pages": 1, "total_results": 0, "results": [] }"""));
            var client = new HttpClient(handler) { BaseAddress = new Uri("https://fake.tmdb-v4.test/") };
            var logger = new CapturingLogger();
            var service = new TMDBMetadataServiceV4(client, Options.Create(new TMDBMetadataServiceV4Options()), new TMDBMetadataServiceV4Context(), logger);

            await service.GetAccountListsAsync("secret-account-42", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Contains("/4/account/secret-account-42/lists", handler.Requests[0].RequestUri!.AbsolutePath);
            var line = Assert.Single(logger.Messages);
            Assert.Equal("TMDB v4 GET 4/account/{id}/lists", line);
        }

        private sealed class CapturingLogger : ILogger<TMDBMetadataServiceV4>
        {
            public List<string> Messages { get; } = [];

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                Messages.Add(formatter(state, exception));
        }

        [Fact]
        public async Task CreateRequestTokenAsync_Success_NoAuthorizationHeaderSetProactively()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true,"request_token":"abc.def"}"""));

            var token = await service.CreateRequestTokenAsync("https://example.com/return", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("abc.def", token);
            Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
            Assert.Null(handler.Requests[0].Headers.Authorization);
        }

        [Fact]
        public async Task CreateAccessTokenAsync_Success_ReturnsAccessTokenAndAccountId()
        {
            var (service, _) = CreateService(_ => JsonResponse("""{"success":true,"access_token":"tok","account_id":"acct1"}"""));

            var (accessToken, accountId) = await service.CreateAccessTokenAsync("req.token", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal("tok", accessToken);
            Assert.Equal("acct1", accountId);
        }

        [Fact]
        public async Task DeleteAccessTokenAsync_Success_SendsDeleteWithBody()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true}"""));

            await service.DeleteAccessTokenAsync("tok", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(HttpMethod.Delete, handler.Requests[0].Method);
            var body = await handler.Requests[0].Content!.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("tok", body);
        }

        [Fact]
        public void SetUserAccessToken_UpdatesHasTokenAndAccountId()
        {
            var (service, _) = CreateService(_ => JsonResponse("{}"));

            Assert.False(service.HasUserAccessToken);

            service.SetUserAccessToken("tok", "acct1");

            Assert.True(service.HasUserAccessToken);
            Assert.Equal("acct1", service.UserAccountId);
        }

        [Theory]
        [MemberData(nameof(WriteMethodsWithoutToken))]
        public async Task WriteMethods_WithoutUserAccessToken_ThrowInvalidOperationException(Func<TMDBMetadataServiceV4, Task> invoke)
        {
            var (service, _) = CreateService(_ => throw new InvalidOperationException("Should not be called."));

            await Assert.ThrowsAsync<InvalidOperationException>(() => invoke(service));
        }

        public static IEnumerable<object[]> WriteMethodsWithoutToken()
        {
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.CreateListAsync("name")) };
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.UpdateListAsync(1, name: "name")) };
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.DeleteListAsync(1)) };
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.AddItemsToListAsync(1, new[] { new TMDBListItem { MediaType = "movie", MediaId = 550 } })) };
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.RemoveItemsFromListAsync(1, new[] { new TMDBListItem { MediaType = "movie", MediaId = 550 } })) };
            yield return new object[] { (Func<TMDBMetadataServiceV4, Task>)(s => s.ClearListAsync(1)) };
        }

        [Fact]
        public async Task CreateListAsync_WithUserAccessToken_SendsBearerAndReturnsId()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true,"id":8503455}"""));
            service.SetUserAccessToken("user-token", "acct1");

            var id = await service.CreateListAsync("My List", description: "desc", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(8503455, id);
            Assert.Equal("Bearer", handler.Requests[0].Headers.Authorization!.Scheme);
            Assert.Equal("user-token", handler.Requests[0].Headers.Authorization!.Parameter);
        }

        [Fact]
        public async Task UpdateListAsync_WithUserAccessToken_SendsPutWithBearer()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true}"""));
            service.SetUserAccessToken("user-token", "acct1");

            await service.UpdateListAsync(1, name: "New Name", cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(HttpMethod.Put, handler.Requests[0].Method);
            Assert.Equal("user-token", handler.Requests[0].Headers.Authorization!.Parameter);
        }

        [Fact]
        public async Task DeleteListAsync_WithUserAccessToken_SendsDeleteWithBearer()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true}"""));
            service.SetUserAccessToken("user-token", "acct1");

            await service.DeleteListAsync(1, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(HttpMethod.Delete, handler.Requests[0].Method);
            Assert.Equal("user-token", handler.Requests[0].Headers.Authorization!.Parameter);
        }

        [Fact]
        public async Task AddItemsToListAsync_WithUserAccessToken_ReturnsPerItemResults()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""
            { "success": true, "results": [ { "media_type": "movie", "media_id": 550, "success": true } ] }
            """));
            service.SetUserAccessToken("user-token", "acct1");

            var results = await service.AddItemsToListAsync(1, new[] { new TMDBListItem { MediaType = "movie", MediaId = 550 } }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(results);
            Assert.True(results[0].Success);
            Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        }

        [Fact]
        public async Task RemoveItemsFromListAsync_WithUserAccessToken_SendsDeleteWithBody()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""
            { "success": true, "results": [ { "media_type": "movie", "media_id": 550, "success": true } ] }
            """));
            service.SetUserAccessToken("user-token", "acct1");

            var results = await service.RemoveItemsFromListAsync(1, new[] { new TMDBListItem { MediaType = "movie", MediaId = 550 } }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Single(results);
            Assert.Equal(HttpMethod.Delete, handler.Requests[0].Method);
            var body = await handler.Requests[0].Content!.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.Contains("550", body);
        }

        [Fact]
        public async Task ClearListAsync_WithUserAccessToken_SendsConfirmQueryParam()
        {
            var (service, handler) = CreateService(_ => JsonResponse("""{"success":true}"""));
            service.SetUserAccessToken("user-token", "acct1");

            await service.ClearListAsync(1, cancellationToken: TestContext.Current.CancellationToken);

            Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
            Assert.Contains("confirm=true", handler.Requests[0].RequestUri!.Query);
        }

        [Fact]
        public async Task NonSuccessStatusCode_Throws()
        {
            var (service, _) = CreateService(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

            await Assert.ThrowsAsync<HttpRequestException>(() => service.GetListDetailsAsync(1, cancellationToken: TestContext.Current.CancellationToken));
        }
    }
}
