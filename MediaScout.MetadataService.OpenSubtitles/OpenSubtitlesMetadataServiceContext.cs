namespace MediaScout.MetadataService.OpenSubtitles
{
    public class OpenSubtitlesMetadataServiceContext
    {
        public string? AuthToken { get; set; }

        // OpenSubtitles' /login response can return a different base_url (e.g. vip-api.opensubtitles.com)
        // that subsequent requests for that session are expected to use.
        public string? BaseUrlOverride { get; set; }
    }
}
