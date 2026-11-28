using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // A single entry in a list's results[] - a trimmed movie/TV summary as TMDB returns it inline
    // on GET /4/list/{list_id}. Deliberately not run through v3's image-path completion (see
    // README/CLAUDE.md note) - PosterPath/BackdropPath are TMDB's raw relative paths.
    public class TMDBListItemSummary
    {
        [JsonPropertyName("id")]
        public int Id { get; set; }

        [JsonPropertyName("media_type")]
        public string? MediaType { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("overview")]
        public string? Overview { get; set; }

        [JsonPropertyName("poster_path")]
        public string? PosterPath { get; set; }

        [JsonPropertyName("backdrop_path")]
        public string? BackdropPath { get; set; }

        [JsonPropertyName("release_date")]
        public string? ReleaseDate { get; set; }

        [JsonPropertyName("vote_average")]
        public double VoteAverage { get; set; }

        [JsonPropertyName("vote_count")]
        public int VoteCount { get; set; }

        [JsonPropertyName("popularity")]
        public double Popularity { get; set; }

        [JsonPropertyName("genre_ids")]
        public List<int> GenreIds { get; set; } = [];
    }
}
