using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SeasonExtended : Season
    {
        public IEnumerable<Artwork>? Artwork { get; set; }
        public IEnumerable<Episode>? Episodes { get; set; }
        public IEnumerable<Trailer>? Trailers { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public IEnumerable<Translation>? Translations { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SeasonExtended)}: {Id}, s{SeriesId}"; }
        }
    }
}
