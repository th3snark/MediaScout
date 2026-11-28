using System.Diagnostics;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Biography
    {
        public string? Language { get; set; }

        [JsonPropertyName("biography")]
        public string? BiographyText { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Biography)}: {Language}"; }
        }
    }
}
