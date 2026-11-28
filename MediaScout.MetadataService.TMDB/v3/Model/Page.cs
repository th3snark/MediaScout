using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    public class Page<T>
    {
        public int PageNumber { get; set; }
        public int TotalResults { get; set; }
        public int TotalPages { get; set; }
        public IEnumerable<T> Results { get; set; } = [];
    }
}
