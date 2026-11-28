using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v3.DependencyInjection
{
    /// <summary>
    /// Sends the configured TMDB token with every request. Without this, only the retry carried the
    /// token, so every request went out unauthenticated, drew a 401 and was sent a second time.
    /// </summary>
    internal sealed class TMDBAuthorizationHandler(TMDBMetadataServiceContext context, IConfiguration? configuration = null) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? token = context.AuthToken;
            if (string.IsNullOrEmpty(token))
            {
                token = configuration?["Services:TMDBServiceSettingsV3:AuthToken"];
            }

            if (!string.IsNullOrEmpty(token) && request.Headers.Authorization == null)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }
}
