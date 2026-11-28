using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Movie
    {
        public bool Adult { get; set; }
        public IEnumerable<AlternativeTitle> AlternativeTitles { get; set; } = [];
        public string? BackdropPath { get; set; }
        public MovieCollection? BelongsToCollection { get; set; }
        public int Budget { get; set; }
        public IEnumerable<MovieGenre> Genres { get; set; } = [];
        public string? HomePage { get; set; }
        public int Id { get; set; }
        public string? ImdbId { get; set; }
        public string? OriginalLanguage { get; set; }
        public string? OriginalTitle { get; set; }
        public string? Overview { get; set; }
        public float Popularity { get; set; }
        public string? PosterPath { get; set; }
        public IEnumerable<ProductionCompany> ProductionCompanies { get; set; } = [];
        public IEnumerable<ProductionCountry> ProductionCountries { get; set; } = [];
        public DateTime? ReleaseDate { get; set; }
        public long Revenue { get; set; }
        public int? Runtime { get; set; }
        public IEnumerable<Language> SpokenLanguages { get; set; } = [];
        public string? Status { get; set; }
        public string? Tagline { get; set; }
        public string? Title { get; set; }
        public bool Video { get; set; }
        public float VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Movie)}: {Id}, {Title} ({ReleaseDate:yyyy})"; }
        }
    }
}
