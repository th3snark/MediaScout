using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    public class Credits
    {
        public int Id { get; set; }
        public IEnumerable<CastMember> Cast { get; set; } = [];
        public IEnumerable<CrewMember> Crew { get; set; } = [];
    }
}
