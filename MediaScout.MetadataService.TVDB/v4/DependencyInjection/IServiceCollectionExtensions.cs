using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http.Headers;
using System.Net.Mime;

namespace MediaScout.MetadataService.TVDB.v4.DependencyInjection
{
    public static class IServiceCollectionExtensions
    {
        public static IServiceCollection AddTVDBMetadataServiceV4(this IServiceCollection services, Action<TVDBMetadataServiceOptions>? configureOptions = null)
        {
            services.AddOptions();

            if (configureOptions != null)
            {
                services.Configure(configureOptions);
            }

            services.TryAddSingleton<TVDBMetadataServiceContext>();
            services.TryAddTransient<TVDBAuthorizationHandler>();

            services.AddHttpClient<ITVDBMetadataService, TVDBMetadataService>("TheTVDBv4", (provider, client) =>
            {
                var options = provider.GetService<IOptions<TVDBMetadataServiceOptions>>()!.Value;

                client.BaseAddress = new Uri(options.BaseAddress);

                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            })
            .AddUnauthorizedRetry(async (serviceProvider, httpRequestMessage, cancellationToken) =>
            {
                var tvdbMetadataService = serviceProvider.GetRequiredService<ITVDBMetadataService>();
                var logger = serviceProvider.GetRequiredService<ILogger<TVDBMetadataService>>();
                logger.LogWarning("TVDB v4 request returned 401; refreshing token and retrying.");
                httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tvdbMetadataService.RefreshTokenAsync());
                return true;
            })
            .AddTransientRetry<TVDBMetadataService>("TVDB v4")
            // Innermost, so every attempt (including a retry) carries the current token.
            .AddHttpMessageHandler<TVDBAuthorizationHandler>();

            // Best-effort, infrequent client for reading TVDB's published OpenAPI spec (a different
            // host than api4.thetvdb.com) to check its latest version - no BaseAddress/retry policy
            // since GetLatestApiSpecVersionAsync already degrades gracefully to "Unable to check".
            services.AddHttpClient("TVDBDocsClient", client =>
            {
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
                client.Timeout = TimeSpan.FromSeconds(10);
            });

            services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<TVDBMetadataServiceOptions>, TVDBMetadataServicePostConfigureOptions>());

            return services;
        }
    }
}
