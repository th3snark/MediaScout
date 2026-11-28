using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    public class MovieImages
    {
        public int Id { get; set; }
        public IEnumerable<MovieImage> Backdrops { get; set; } = [];
        public IEnumerable<MovieImage> Posters { get; set; } = [];
    }
}
