using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AggregateCrewJob
    {
        public string? Job { get; set; }
        public int EpisodeCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{Job} ({EpisodeCount}ep)"; }
        }
    }
}
