using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Artwork
    {
        public long Id { get; set; }
        public string? Image { get; set; }
        public string? Thumbnail { get; set; }
        public int? ThumbnailHeight { get; set; }
        public int? ThumbnailWidth { get; set; }
        public string? Language { get; set; }
        public int Type { get; set; }
        public int Score { get; set; }
        public int? Height { get; set; }
        public int? Width { get; set; }
        public bool IncludesText { get; set; }
        public ArtworkStatus? Status { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public long? UpdatedAt { get; set; }
        public int? EpisodeId { get; set; }
        public int? MovieId { get; set; }
        public int? NetworkId { get; set; }
        public int? PeopleId { get; set; }
        public int? SeasonId { get; set; }
        public int? SeriesId { get; set; }
        public int? SeriesPeopleId { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Artwork)}: {Id}, {Type}, {Image}"; }
        }
    }
}
