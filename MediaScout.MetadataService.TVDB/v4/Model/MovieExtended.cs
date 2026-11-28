using System.Collections.Generic;
using System.Diagnostics;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class MovieExtended : Movie
    {
        public IEnumerable<Artwork>? Artworks { get; set; }
        public IEnumerable<string>? AudioLanguages { get; set; }
        public IEnumerable<AwardBaseRecord>? Awards { get; set; }
        public string? BoxOffice { get; set; }
        public string? BoxOfficeUS { get; set; }
        public string? Budget { get; set; }
        public IEnumerable<Character>? Characters { get; set; }
        public Companies? Companies { get; set; }
        public IEnumerable<ContentRating>? ContentRatings { get; set; }

        [JsonPropertyName("first_release")]
        public Release? FirstRelease { get; set; }

        public IEnumerable<Genre>? Genres { get; set; }
        public IEnumerable<Inspiration>? Inspirations { get; set; }
        public IEnumerable<Model.List>? Lists { get; set; }
        public string? OriginalCountry { get; set; }
        public string? OriginalLanguage { get; set; }

        [JsonPropertyName("production_countries")]
        public IEnumerable<ProductionCountry>? ProductionCountries { get; set; }

        public IEnumerable<Release>? Releases { get; set; }
        public IEnumerable<RemoteId>? RemoteIds { get; set; }

        [JsonPropertyName("spoken_languages")]
        public IEnumerable<string>? SpokenLanguages { get; set; }

        public IEnumerable<Studio>? Studios { get; set; }
        public IEnumerable<string>? SubtitleLanguages { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public IEnumerable<Trailer>? Trailers { get; set; }
        public TranslationExtended? Translations { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(MovieExtended)}: {Id}, {Name} ({Year})"; }
        }
    }
}
