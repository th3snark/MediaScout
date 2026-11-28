using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // GET /infos/formats response data.
    public class SubtitleFormats
    {
        // A member can't share its enclosing type's name (CS0542) - explicit attribute needed here
        // since every other property elsewhere in this project relies on the snake_case naming
        // policy alone.
        [JsonPropertyName("subtitle_formats")]
        public List<string>? Formats { get; set; }

        public List<string>? InfoFormats { get; set; }
    }
}
