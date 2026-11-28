using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System;

namespace MediaScout.MetadataService.TVDB.v4
{
    internal class TVDBMetadataServicePostConfigureOptions : IPostConfigureOptions<TVDBMetadataServiceOptions>
    {
        private readonly IConfiguration _configuration;

        public TVDBMetadataServicePostConfigureOptions(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void PostConfigure(string? name, TVDBMetadataServiceOptions options)
        {
            Initialize(options);

            if (string.IsNullOrEmpty(options.ApiKey))
            {
                throw new InvalidOperationException("ApiKey must be configured.");
            }

            if (string.IsNullOrEmpty(options.Pin))
            {
                throw new InvalidOperationException("Pin must be configured.");
            }

            if (!Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var _))
            {
                options.BaseAddress = "https://api4.thetvdb.com/";
            }

            if (string.IsNullOrWhiteSpace(options.CacheDirectory))
            {
                options.CacheDirectory = TVDBMetadataServiceOptions.GetDefaultCacheDirectory();
            }

            if (string.IsNullOrWhiteSpace(options.SpecVersionCacheDirectory))
            {
                options.SpecVersionCacheDirectory = TVDBMetadataServiceOptions.GetDefaultSpecVersionCacheDirectory();
            }

            if (options.CacheDuration <= TimeSpan.Zero)
            {
                options.CacheDuration = TimeSpan.FromDays(14);
            }
        }

        private void Initialize(TVDBMetadataServiceOptions options)
        {
            //If there's no ApiKey try to read values from Configuration
            if (string.IsNullOrEmpty(options.ApiKey))
            {
                var newOptions = _configuration.GetSection(nameof(TVDBMetadataServiceOptions)).Get<TVDBMetadataServiceOptions>();
                if (newOptions != null)
                {
                    options.ApiKey = newOptions.ApiKey;
                    options.Pin = newOptions.Pin;
                    options.CacheEnabled = newOptions.CacheEnabled;
                    options.CacheDirectory = newOptions.CacheDirectory;
                    options.SpecVersionCacheDirectory = newOptions.SpecVersionCacheDirectory;
                    options.CacheDuration = newOptions.CacheDuration;
                }
            }
        }
    }
}
