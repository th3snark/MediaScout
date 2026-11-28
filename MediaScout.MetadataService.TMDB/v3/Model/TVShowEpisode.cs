using System;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVShowEpisode
    {
        public DateTime? AirDate { get; set; }
        public int EpisodeNumber { get; set; }
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Overview { get; set; }
        public string? ProductionCode { get; set; }
        public int SeasonNumber { get; set; }
        public int ShowId { get; set; }
        public string? StillPath { get; set; }
        public float VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVShowEpisode)}: {Id}, {Name} ({AirDate:yyyy}), [Season: {SeasonNumber}, Episode: {EpisodeNumber}]"; }
        }
    }
}
