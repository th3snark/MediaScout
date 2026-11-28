using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // GET /4/list/{list_id}/item_status response.
    public class ListItemStatus
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("media_id")]
        public int MediaId { get; set; }

        [JsonPropertyName("media_type")]
        public string? MediaType { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
