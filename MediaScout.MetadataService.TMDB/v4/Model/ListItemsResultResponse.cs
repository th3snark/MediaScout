using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // POST/DELETE /4/list/{list_id}/items response envelope.
    internal class ListItemsResultResponse
    {
        [JsonPropertyName("results")]
        public List<ListItemResult> Results { get; set; } = [];

        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
