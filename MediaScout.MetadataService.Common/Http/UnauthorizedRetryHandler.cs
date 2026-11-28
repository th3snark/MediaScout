using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.Common.Http
{
    /// <summary>
    /// On a 401 response, asks the owning service to refresh its credentials (the delegate may also re-apply them to
    /// the request) and sends the same request once more. Returning false from the delegate means there is nothing
    /// to refresh, so the 401 is returned as is.
    /// </summary>
    public sealed class UnauthorizedRetryHandler : DelegatingHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<bool>> _refreshCredentials;

        public UnauthorizedRetryHandler(Func<HttpRequestMessage, CancellationToken, Task<bool>> refreshCredentials)
        {
            _refreshCredentials = refreshCredentials ?? throw new ArgumentNullException(nameof(refreshCredentials));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized || !await _refreshCredentials(request, cancellationToken))
            {
                return response;
            }

            response.Dispose();
            return await base.SendAsync(request, cancellationToken);
        }
    }
}
