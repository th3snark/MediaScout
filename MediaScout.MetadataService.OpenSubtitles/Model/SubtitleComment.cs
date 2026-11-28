using System;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // One entry in GET /subtitles/{id}/comments' data[].
    public class SubtitleComment
    {
        public string? Comment { get; set; }
        public DateTimeOffset? CreatedAt { get; set; }
        public SubtitleCommentAuthor? User { get; set; }
    }

    public class SubtitleCommentAuthor
    {
        public long UserId { get; set; }
        public string? Nickname { get; set; }
    }
}
