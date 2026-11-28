using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // Request shape for POST/DELETE /4/list/{list_id}/items - one entry per movie/TV item.
    public class TMDBListItem
    {
        [JsonPropertyName("media_type")]
        public string? MediaType { get; set; }

        [JsonPropertyName("media_id")]
        public int MediaId { get; set; }
    }
}
