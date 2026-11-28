using System.Diagnostics;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class InspirationType
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Description { get; set; }

        [JsonPropertyName("reference_name")]
        public string? ReferenceName { get; set; }

        public string? Url { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(InspirationType)}: {Id}, {Name}"; }
        }
    }
}
