namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // Mirrors the documented /subtitles query parameters (opensubtitles.stoplight.io). Movies use
    // ImdbId/TmdbId directly; episodes use ParentImdbId/ParentTmdbId + SeasonNumber/EpisodeNumber.
    public class SubtitleSearchQuery
    {
        public string? ImdbId { get; set; }
        public string? TmdbId { get; set; }
        public string? ParentImdbId { get; set; }
        public string? ParentTmdbId { get; set; }
        public int? SeasonNumber { get; set; }
        public int? EpisodeNumber { get; set; }
        public string? Languages { get; set; }
        public string? Type { get; set; }
        public string? Query { get; set; }
        public string? MovieHash { get; set; }
    }
}
