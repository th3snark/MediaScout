using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // GET /4/list/{list_id} response - the list's own metadata plus a page of its items.
    public class TMDBList
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("average_rating")]
        public double AverageRating { get; set; }

        [JsonPropertyName("item_count")]
        public int ItemCount { get; set; }

        [JsonPropertyName("iso_639_1")]
        public string? Iso6391 { get; set; }

        [JsonPropertyName("iso_3166_1")]
        public string? Iso31661 { get; set; }

        [JsonPropertyName("public")]
        public bool Public { get; set; }

        [JsonPropertyName("revenue")]
        public long Revenue { get; set; }

        [JsonPropertyName("runtime")]
        public int Runtime { get; set; }

        [JsonPropertyName("sort_by")]
        public string? SortBy { get; set; }

        [JsonPropertyName("page")]
        public int PageNumber { get; set; }

        [JsonPropertyName("total_pages")]
        public int TotalPages { get; set; }

        [JsonPropertyName("total_results")]
        public int TotalResults { get; set; }

        [JsonPropertyName("results")]
        public List<TMDBListItemSummary> Results { get; set; } = [];
    }
}
