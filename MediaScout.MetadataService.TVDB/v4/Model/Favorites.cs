using System.Collections.Generic;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    public class Favorites
    {
        public IEnumerable<int>? Series { get; set; }
        public IEnumerable<int>? Movies { get; set; }
        public IEnumerable<int>? Episodes { get; set; }
        public IEnumerable<int>? Artwork { get; set; }
        public IEnumerable<int>? People { get; set; }
        public IEnumerable<int>? Lists { get; set; }
    }
}
