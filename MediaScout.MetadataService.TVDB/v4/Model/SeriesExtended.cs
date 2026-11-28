using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SeriesExtended : Series
    {
        public IEnumerable<Artwork>? Artworks { get; set; }
        public IEnumerable<Company>? Companies { get; set; }
        public IEnumerable<Genre>? Genres { get; set; }
        public IEnumerable<Trailer>? Trailers { get; set; }
        public IEnumerable<Model.List>? Lists { get; set; }
        public IEnumerable<RemoteId>? RemoteIds { get; set; }
        public IEnumerable<Character>? Characters { get; set; }
        public AirsDays? AirsDays { get; set; }
        public string? AirsTime { get; set; }
        public IEnumerable<Season>? Seasons { get; set; }
        public string? Abbreviation { get; set; }
        public IEnumerable<ContentRating>? ContentRatings { get; set; }
        public Company? OriginalNetwork { get; set; }
        public Company? LatestNetwork { get; set; }
        public string? Overview { get; set; }
        public IEnumerable<SeasonType>? SeasonTypes { get; set; }
        public IEnumerable<TagOption>? Tags { get; set; }
        public TranslationExtended? Translations { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SeriesExtended)}: {Id}, {Name} ({FirstAired})"; }
        }
    }
}
