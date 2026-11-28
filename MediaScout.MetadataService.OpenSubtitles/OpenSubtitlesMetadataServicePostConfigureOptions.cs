using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using System;

namespace MediaScout.MetadataService.OpenSubtitles
{
    internal class OpenSubtitlesMetadataServicePostConfigureOptions : IPostConfigureOptions<OpenSubtitlesMetadataServiceOptions>
    {
        private readonly IConfiguration _configuration;

        public OpenSubtitlesMetadataServicePostConfigureOptions(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void PostConfigure(string? name, OpenSubtitlesMetadataServiceOptions options)
        {
            Initialize(options);

            if (string.IsNullOrEmpty(options.ApiKey))
            {
                throw new InvalidOperationException("ApiKey must be configured.");
            }

            if (string.IsNullOrEmpty(options.UserAgent))
            {
                throw new InvalidOperationException("UserAgent must be configured.");
            }

            if (!Uri.TryCreate(options.BaseAddress, UriKind.Absolute, out var _))
            {
                options.BaseAddress = "https://api.opensubtitles.com/api/v1/";
            }

            if (string.IsNullOrWhiteSpace(options.CacheDirectory))
            {
                options.CacheDirectory = OpenSubtitlesMetadataServiceOptions.GetDefaultCacheDirectory();
            }

            if (options.CacheDuration <= TimeSpan.Zero)
            {
                options.CacheDuration = TimeSpan.FromDays(14);
            }
        }

        private void Initialize(OpenSubtitlesMetadataServiceOptions options)
        {
            //If there's no ApiKey try to read values from Configuration
            if (string.IsNullOrEmpty(options.ApiKey))
            {
                var newOptions = _configuration.GetSection(nameof(OpenSubtitlesMetadataServiceOptions)).Get<OpenSubtitlesMetadataServiceOptions>();
                if (newOptions != null)
                {
                    options.ApiKey = newOptions.ApiKey;
                    options.UserAgent = newOptions.UserAgent;
                    options.Username = newOptions.Username;
                    options.Password = newOptions.Password;
                    options.CacheEnabled = newOptions.CacheEnabled;
                    options.CacheDirectory = newOptions.CacheDirectory;
                    options.CacheDuration = newOptions.CacheDuration;
                }
            }
        }
    }
}
