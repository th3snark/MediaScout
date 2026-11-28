using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVShowSummary
    {
        public string? BackdropPath { get; set; }
        public DateTime? FirstAirDate { get; set; }
        public IEnumerable<int> GenreIds { get; set; } = [];
        public int Id { get; set; }
        public string? Name { get; set; }
        public IEnumerable<string> OriginCountry { get; set; } = [];
        public string? OriginalLanguage { get; set; }
        public string? OriginalName { get; set; }
        public string? Overview { get; set; }
        public float Popularity { get; set; }
        public string? PosterPath { get; set; }
        public float VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVShowSummary)}: {Id}, {Name} ({FirstAirDate:yyyy})"; }
        }
    }
}
