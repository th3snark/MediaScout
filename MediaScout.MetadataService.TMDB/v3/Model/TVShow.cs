using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVShow
    {
        public string? BackdropPath { get; set; }
        public IEnumerable<Person> CreatedBy { get; set; } = [];
        public IEnumerable<int> EpisodeRunTime { get; set; } = [];
        public DateTime? FirstAirDate { get; set; }
        public IEnumerable<TVShowGenre> Genres { get; set; } = [];
        public string? HomePage { get; set; }
        public int Id { get; set; }
        public bool InProduction { get; set; }
        public IEnumerable<string> Languages { get; set; } = [];
        public DateTime? LastAirDate { get; set; }
        public TVShowEpisode? LastEpisodeToAir { get; set; }
        public string? Name { get; set; }
        public TVShowEpisode? NextEpisodeToAir { get; set; }
        public IEnumerable<Network> Networks { get; set; } = [];
        public int? NumberOfEpisodes { get; set; }
        public int NumberOfSeasons { get; set; }
        public IEnumerable<string> OriginCountry { get; set; } = [];
        public string? OriginalLanguage { get; set; }
        public string? OriginalName { get; set; }
        public string? Overview { get; set; }
        public float Popularity { get; set; }
        public string? PosterPath { get; set; }
        public IEnumerable<ProductionCompany> ProductionCompanies { get; set; } = [];
        public IEnumerable<TVShowSeason> Seasons { get; set; } = [];
        public string? Status { get; set; }
        public string? Type { get; set; }
        public float VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVShow)}: {Id}, {Name} ({FirstAirDate:yyyy})"; }
        }
    }
}
