using System.Collections.Generic;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    public class SubtitleSearchResponse
    {
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public List<Subtitle>? Data { get; set; }
    }
}
