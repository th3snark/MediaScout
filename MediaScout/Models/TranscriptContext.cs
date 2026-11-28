namespace MediaScout.Models
{
    public enum TranscriptMediaType
    {
        None,   // generic/startup/non-item-scoped messages
        Movie,
        TVShow
    }

    // Attached to every TranscriptEntry so a row's context (which movie/show/season/episode/file
    // it's about) can be read directly off the row - see TranscriptEntry/TranscriptPanel.xaml.
    public sealed record TranscriptContext(
        TranscriptMediaType MediaType,
        string? ItemName,
        int? Season = null,
        int? Episode = null,
        string? FolderPath = null,
        string? FileName = null,
        string? SeasonTitle = null,
        string? EpisodeTitle = null)
    {
        public static readonly TranscriptContext None = new(TranscriptMediaType.None, null);
    }
}
