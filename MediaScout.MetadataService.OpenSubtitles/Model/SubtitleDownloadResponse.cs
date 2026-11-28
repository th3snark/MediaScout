namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    public class SubtitleDownloadResponse
    {
        public string? Link { get; set; }
        public string? FileName { get; set; }
        public int Requests { get; set; }
        public int Remaining { get; set; }
        public string? Message { get; set; }
    }
}
