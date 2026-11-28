using System;
using System.IO;

namespace MediaScout.MetadataService.TVDB.v4
{
    public class TVDBMetadataServiceOptions
    {
        public string BaseAddress { get; set; } = "https://api4.thetvdb.com/";
        public string? ApiKey { get; set; }
        public string? Pin { get; set; }

        public bool CacheEnabled { get; set; } = true;
        public string CacheDirectory { get; set; } = GetDefaultCacheDirectory();
        public TimeSpan CacheDuration { get; set; } = TimeSpan.FromDays(14);

        // Shared with TMDBMetadataServiceOptions' own default - same folder, distinct filenames
        // (tmdb-api-spec-version.json / tvdb-api-spec-version.json) - kept apart from TVCache since
        // a live API spec-version check isn't series/episode data.
        public string SpecVersionCacheDirectory { get; set; } = GetDefaultSpecVersionCacheDirectory();

        public static string GetDefaultCacheDirectory() =>
           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout", "Cache", "TVCache");

        public static string GetDefaultSpecVersionCacheDirectory() =>
           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout", "Cache", "SpecVersionCache");
    }
}
