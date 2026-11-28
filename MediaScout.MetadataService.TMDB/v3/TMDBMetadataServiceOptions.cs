using System;
using System.IO;

namespace MediaScout.MetadataService.TMDB.v3
{
    public class TMDBMetadataServiceOptions
    {
        public string BaseAddress { get; set; } = "https://api.themoviedb.org/";
        public string? Username { get; set; }
        public string? Password { get; set; }
        public bool AutoCompleteImagePaths { get; set; } = true;

        public bool CacheEnabled { get; set; } = true;
        public string CacheDirectory { get; set; } = GetDefaultCacheDirectory();
        public TimeSpan CacheDuration { get; set; } = TimeSpan.FromDays(14);

        // Shared with TVDBMetadataServiceOptions' own default - same folder, distinct filenames
        // (tmdb-api-spec-version.json / tvdb-api-spec-version.json) - kept apart from MovieCache
        // since a live API spec-version check isn't movie data.
        public string SpecVersionCacheDirectory { get; set; } = GetDefaultSpecVersionCacheDirectory();

        public static string GetDefaultCacheDirectory() =>
           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout", "Cache", "MovieCache");

        public static string GetDefaultSpecVersionCacheDirectory() =>
           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout", "Cache", "SpecVersionCache");
    }
}
