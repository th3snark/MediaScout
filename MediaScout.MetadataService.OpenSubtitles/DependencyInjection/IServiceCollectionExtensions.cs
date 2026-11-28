using MediaScout.MetadataService.Common.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http.Headers;
using System.Net.Mime;

namespace MediaScout.MetadataService.OpenSubtitles.DependencyInjection
{
    public static class IServiceCollectionExtensions
    {
        public static IServiceCollection AddOpenSubtitlesMetadataService(this IServiceCollection services, Action<OpenSubtitlesMetadataServiceOptions>? configureOptions = null)
        {
            services.AddOptions();

            if (configureOptions != null)
            {
                services.Configure(configureOptions);
            }

            services.TryAddSingleton<OpenSubtitlesMetadataServiceContext>();

            services.AddHttpClient<IOpenSubtitlesMetadataService, OpenSubtitlesMetadataService>("OpenSubtitles", (provider, client) =>
            {
                var options = provider.GetService<IOptions<OpenSubtitlesMetadataServiceOptions>>()!.Value;

                client.BaseAddress = new Uri(options.BaseAddress);

                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));

                // Required on every request, not just after a 401 - unlike TMDB/TVDB's bearer token.
                client.DefaultRequestHeaders.Add("Api-Key", options.ApiKey);
                client.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
            })
            .AddUnauthorizedRetry(async (serviceProvider, httpRequestMessage, cancellationToken) =>
            {
                var openSubtitlesMetadataService = serviceProvider.GetRequiredService<IOpenSubtitlesMetadataService>();
                var token = await openSubtitlesMetadataService.RefreshTokenAsync();
                if (token == null)
                {
                    return false;
                }

                httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                return true;
            })
            .AddTransientRetry<OpenSubtitlesMetadataService>("OpenSubtitles");

            services.TryAddEnumerable(ServiceDescriptor.Singleton<IPostConfigureOptions<OpenSubtitlesMetadataServiceOptions>, OpenSubtitlesMetadataServicePostConfigureOptions>());

            return services;
        }
    }
}
