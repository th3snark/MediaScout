using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // Per-item outcome in the results[] of POST/DELETE /4/list/{list_id}/items.
    public class ListItemResult
    {
        [JsonPropertyName("media_type")]
        public string? MediaType { get; set; }

        [JsonPropertyName("media_id")]
        public int MediaId { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
