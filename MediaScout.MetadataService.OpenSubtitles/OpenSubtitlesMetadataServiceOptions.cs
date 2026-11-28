using System;
using System.IO;

namespace MediaScout.MetadataService.OpenSubtitles
{
    public class OpenSubtitlesMetadataServiceOptions
    {
        public string BaseAddress { get; set; } = "https://api.opensubtitles.com/api/v1/";
        public string? ApiKey { get; set; }
        public string? UserAgent { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }

        public bool CacheEnabled { get; set; } = true;
        public string CacheDirectory { get; set; } = GetDefaultCacheDirectory();
        public TimeSpan CacheDuration { get; set; } = TimeSpan.FromDays(14);

        public static string GetDefaultCacheDirectory() =>
           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaScout", "Cache", "SubtitleCache");
    }
}
