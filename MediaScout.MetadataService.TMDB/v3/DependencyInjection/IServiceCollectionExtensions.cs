using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v3.DependencyInjection
{
    public static class IServiceCollectionExtensions
    {
        public static IServiceCollection AddTMDBMetadataService(this IServiceCollection services, Action<TMDBMetadataServiceOptions>? configureOptions = null)
        {
            services.AddOptions();

            if (configureOptions != null)
            {
                services.Configure(configureOptions);
            }

            services.TryAddSingleton<TMDBMetadataServiceContext>();
            services.TryAddTransient<TMDBAuthorizationHandler>();

            services.AddHttpClient<ITMDBMetadataService, TMDBMetadataService>((provider, client) =>
            {
                var options = provider.GetService<IOptions<TMDBMetadataServiceOptions>>()!.Value;

                client.BaseAddress = new Uri(options.BaseAddress);

                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            })
            .AddUnauthorizedRetry((serviceProvider, httpRequestMessage, cancellationToken) =>
            {
                var context = serviceProvider.GetRequiredService<TMDBMetadataServiceContext>();
                var configuration = serviceProvider.GetService<IConfiguration>();
                var logger = serviceProvider.GetRequiredService<ILogger<TMDBMetadataService>>();

                //Read the non-expiring auth token from the config
                context.AuthToken = configuration!["Services:TMDBServiceSettingsV3:AuthToken"];

                logger.LogWarning("TMDB request returned 401; re-applied the configured auth token and is retrying.");

                httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AuthToken);
                return Task.FromResult(true);
            })
            .AddTransientRetry<TMDBMetadataService>("TMDB")
            // Innermost, so every attempt (including a retry) carries the token.
            .AddHttpMessageHandler<TMDBAuthorizationHandler>();

            // Best-effort, infrequent client for reading TMDB's published OpenAPI spec (a different
            // host than api.themoviedb.org) to check its latest version - no BaseAddress/retry policy
            // since GetLatestApiSpecVersionAsync already degrades gracefully to "Unable to check".
            services.AddHttpClient("TMDBDocsClient", client =>
            {
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
                client.Timeout = TimeSpan.FromSeconds(10);
            });

            services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<TMDBMetadataServiceOptions>, TMDBMetadataServicePostConfigureOptions>());

            return services;
        }
    }
}
