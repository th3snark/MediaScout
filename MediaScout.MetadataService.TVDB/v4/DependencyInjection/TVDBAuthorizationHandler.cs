using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TVDB.v4.DependencyInjection
{
    /// <summary>
    /// Sends the token the service already holds with every request. Without this, each request left
    /// unauthenticated, drew a 401 and paid for a fresh login before being retried; the retry policy
    /// still refreshes an expired token, but only that one time rather than on every call.
    /// </summary>
    internal sealed class TVDBAuthorizationHandler(TVDBMetadataServiceContext context) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? token = context.AuthToken;
            bool isLogin = request.RequestUri?.AbsolutePath.EndsWith("/login", System.StringComparison.OrdinalIgnoreCase) == true;

            if (!string.IsNullOrEmpty(token) && !isLogin && request.Headers.Authorization == null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
