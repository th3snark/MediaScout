using System.Collections.Generic;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    /// <summary>What TMDB's /find answers for an ID at another site (an IMDb or TheTVDB ID): the movies and the TV shows that have it.</summary>
    public class FindResults
    {
        public IReadOnlyList<MovieSummary> MovieResults { get; set; } = [];
        public IReadOnlyList<TVShowSummary> TVResults { get; set; } = [];
    }
}
