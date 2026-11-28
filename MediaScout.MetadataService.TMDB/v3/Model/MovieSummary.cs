using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class MovieSummary
    {
        public bool Adult { get; set; }
        public string? BackdropPath { get; set; }
        public IEnumerable<int> GenreIds { get; set; } = [];
        public int Id { get; set; }
        public string? OriginalLanguage { get; set; }
        public string? OriginalTitle { get; set; }
        public string? Overview { get; set; }
        public float Popularity { get; set; }
        public string? PosterPath { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public string? Title { get; set; }
        public bool Video { get; set; }
        public float VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(MovieSummary)}: {Id}, {Title} ({ReleaseDate:yyyy})"; }
        }
    }
}
