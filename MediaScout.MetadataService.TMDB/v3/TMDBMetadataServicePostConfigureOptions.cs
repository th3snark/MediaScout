using Microsoft.Extensions.Options;
using System;

namespace MediaScout.MetadataService.TMDB.v3
{
    internal class TMDBMetadataServicePostConfigureOptions : IPostConfigureOptions<TMDBMetadataServiceOptions>
    {
        public void PostConfigure(string? name, TMDBMetadataServiceOptions options)
        {
            if (!Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var _))
            {
                options.BaseAddress = "https://api.themoviedb.org/";
            }

            if (string.IsNullOrWhiteSpace(options.CacheDirectory))
            {
                options.CacheDirectory = TMDBMetadataServiceOptions.GetDefaultCacheDirectory();
            }

            if (string.IsNullOrWhiteSpace(options.SpecVersionCacheDirectory))
            {
                options.SpecVersionCacheDirectory = TMDBMetadataServiceOptions.GetDefaultSpecVersionCacheDirectory();
            }

            if (options.CacheDuration <= TimeSpan.Zero)
            {
                options.CacheDuration = TimeSpan.FromDays(14);
            }
        }
    }
}
