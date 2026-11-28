using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AggregateCrewMember
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Department { get; set; }
        public string? ProfilePath { get; set; }
        public IEnumerable<AggregateCrewJob> Jobs { get; set; } = [];

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AggregateCrewMember)}: {Id}, {Name} ({Department})"; }
        }
    }
}
