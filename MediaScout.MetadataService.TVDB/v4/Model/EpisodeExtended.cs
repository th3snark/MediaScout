using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class EpisodeExtended : Episode
    {
        public string? ProductionCode { get; set; }
        public IEnumerable<AwardBaseRecord>? Awards { get; set; }
        public IEnumerable<AwardNomineeBaseRecord>? Nominations { get; set; }
        public IEnumerable<Character>? Characters { get; set; }
        public IEnumerable<Company>? Companies { get; set; }
        public IEnumerable<ContentRating>? ContentRatings { get; set; }
        public IEnumerable<RemoteId>? RemoteIds { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public IEnumerable<Trailer>? Trailers { get; set; }
        public IEnumerable<Company>? Networks { get; set; }
        public IEnumerable<Company>? Studios { get; set; }
        public TranslationExtended? Translations { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(EpisodeExtended)}: {Id}, s{SeasonNumber}e{Number} {Name} ({Aired})"; }
        }
    }
}
