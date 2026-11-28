using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SearchResult
    {
        public IEnumerable<string>? Aliases { get; set; }
        public IEnumerable<string>? Companies { get; set; }
        public string? CompanyType { get; set; }
        public string? Country { get; set; }
        public string? Director { get; set; }

        [JsonPropertyName("first_air_time")]
        public string? FirstAirTime { get; set; }

        public IEnumerable<string>? Genres { get; set; }
        public string? Id { get; set; }
        [JsonPropertyName("image_url")]
        public string? ImageUrl { get; set; }

        [JsonPropertyName("is_official")]
        public bool? IsOfficial { get; set; }

        public string? Name { get; set; }

        [JsonPropertyName("name_translated")]
        public string? NameTranslated { get; set; }

        public string? Network { get; set; }
        public string? ObjectID { get; set; }
        public string? OfficialList { get; set; }
        public string? Overview { get; set; }
        public Dictionary<string, string>? Overviews { get; set; }

        [JsonPropertyName("overview_translated")]
        public IEnumerable<string>? OverviewTranslated { get; set; }

        public string? Poster { get; set; }
        public IEnumerable<string>? Posters { get; set; }

        [JsonPropertyName("primary_language")]
        public string? PrimaryLanguage { get; set; }

        [JsonPropertyName("remote_ids")]
        public IEnumerable<RemoteId>? RemoteIds { get; set; }

        public string? Slug { get; set; }
        public string? Status { get; set; }
        public IEnumerable<string>? Studios { get; set; }
        public string? Title { get; set; }
        public string? Thumbnail { get; set; }
        public Dictionary<string, string>? Translations { get; set; }
        public IEnumerable<string>? TranslationsWithLang { get; set; }

        [JsonPropertyName("tvdb_id")]
        public string? TvdbId { get; set; }

        public string? Type { get; set; }
        public string? Year { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SearchResult)}: {TvdbId}, {Name} ({Year})"; }
        }
    }
}
