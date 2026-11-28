using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    public class PersonImages
    {
        public int Id { get; set; }
        public IEnumerable<PersonImage> Profiles { get; set; } = [];
    }
}
