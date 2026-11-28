using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class EntityUpdate
    {
        public string? EntityType { get; set; }
        public int MethodInt { get; set; }
        public string? Method { get; set; }
        public string? ExtraInfo { get; set; }
        public int? UserId { get; set; }
        public string? RecordType { get; set; }
        public long RecordId { get; set; }
        public long TimeStamp { get; set; }
        public long? SeriesId { get; set; }
        public long? MergeToId { get; set; }
        public string? MergeToEntityType { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(EntityUpdate)}: {EntityType}, {Method}, {RecordId}"; }
        }
    }
}
