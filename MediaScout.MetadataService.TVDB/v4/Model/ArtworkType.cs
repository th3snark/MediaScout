using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class ArtworkType
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? ImageFormat { get; set; }
        public string? RecordType { get; set; }
        public int? Height { get; set; }
        public int? Width { get; set; }
        public int? ThumbHeight { get; set; }
        public int? ThumbWidth { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(ArtworkType)}: {Id}, {Name}"; }
        }
    }
}
