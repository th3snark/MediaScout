using System;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVShowSeason
    {
        public DateTime? AirDate { get; set; }
        public int EpisodeCount { get; set; }
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Overview { get; set; }
        public string? PosterPath { get; set; }
        public int SeasonNumber { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVShowSeason)}: {Id}, {Name} ({AirDate:yyyy}), [Season: {SeasonNumber}]"; }
        }
    }
}
