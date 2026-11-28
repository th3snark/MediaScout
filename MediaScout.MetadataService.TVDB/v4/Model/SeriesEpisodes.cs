using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SeriesEpisodes
    {
        public Series? Series { get; set; }
        public IEnumerable<Episode>? Episodes { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SeriesEpisodes)}: {Series?.Id}, {Series?.Name} ({Series?.FirstAired})"; }
        }
    }
}
