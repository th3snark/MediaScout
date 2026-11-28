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

namespace MediaScout.MetadataService.TMDB.v4.DependencyInjection
{
    public static class IServiceCollectionExtensions
    {
        public static IServiceCollection AddTMDBMetadataServiceV4(this IServiceCollection services, Action<TMDBMetadataServiceV4Options>? configureOptions = null)
        {
            services.AddOptions();

            if (configureOptions != null)
            {
                services.Configure(configureOptions);
            }

            services.TryAddSingleton<TMDBMetadataServiceV4Context>();

            services.AddHttpClient<ITMDBMetadataServiceV4, TMDBMetadataServiceV4>((provider, client) =>
            {
                var options = provider.GetService<IOptions<TMDBMetadataServiceV4Options>>()!.Value;

                client.BaseAddress = new Uri(options.BaseAddress);

                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            })
            .AddUnauthorizedRetry((serviceProvider, httpRequestMessage, cancellationToken) =>
            {
                var context = serviceProvider.GetRequiredService<TMDBMetadataServiceV4Context>();
                var configuration = serviceProvider.GetService<IConfiguration>();
                var logger = serviceProvider.GetRequiredService<ILogger<TMDBMetadataServiceV4>>();

                // Same non-expiring token v3 reads from this exact config key - see
                // TMDBMetadataServiceV4Context.AuthToken.
                context.AuthToken = configuration!["Services:TMDBServiceSettingsV3:AuthToken"];

                logger.LogWarning("TMDB v4 request returned 401; re-applied the configured auth token and is retrying.");

                // Don't clobber a request that was deliberately sent with the user access token
                // (list-write calls) - if that token itself is invalid, retrying with the static
                // app token would still fail, which is the correct outcome.
                var isUserAuthorizedRequest = context.UserAccessToken != null &&
                   httpRequestMessage.Headers.Authorization?.Parameter == context.UserAccessToken;

                if (!isUserAuthorizedRequest)
                {
                    httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AuthToken);
                }

                return Task.FromResult(true);
            })
            .AddTransientRetry<TMDBMetadataServiceV4>("TMDB v4");

            services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<TMDBMetadataServiceV4Options>, TMDBMetadataServicePostConfigureOptionsV4>());

            return services;
        }
    }
}
