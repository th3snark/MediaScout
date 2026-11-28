using System.Diagnostics;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Inspiration
    {
        public long Id { get; set; }
        public string? Type { get; set; }

        [JsonPropertyName("type_name")]
        public string? TypeName { get; set; }

        public string? Url { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Inspiration)}: {Id}, {TypeName}"; }
        }
    }
}
