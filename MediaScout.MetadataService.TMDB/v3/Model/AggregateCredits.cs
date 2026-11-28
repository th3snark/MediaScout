using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    public class AggregateCredits
    {
        public int Id { get; set; }
        public IEnumerable<AggregateCrewMember> Crew { get; set; } = [];
    }
}
