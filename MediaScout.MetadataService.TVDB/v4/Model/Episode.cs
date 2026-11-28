using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Episode
    {
        public long Id { get; set; }
        public long SeriesId { get; set; }
        public string? Name { get; set; }
        public string? Aired { get; set; }
        public int? Runtime { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public string? Overview { get; set; }
        public string? Image { get; set; }
        public int? ImageType { get; set; }
        public int IsMovie { get; set; }
        public IEnumerable<Season>? Seasons { get; set; }
        public int Number { get; set; }
        public int? AbsoluteNumber { get; set; }
        public int SeasonNumber { get; set; }
        public string? SeasonName { get; set; }
        public string? LastUpdated { get; set; }
        public string? FinaleType { get; set; }
        public int? AirsAfterSeason { get; set; }
        public int? AirsBeforeSeason { get; set; }
        public int? AirsBeforeEpisode { get; set; }
        public int? LinkedMovie { get; set; }
        public string? Year { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Episode)}: {Id}, s{SeasonNumber}e{Number} {Name} ({Aired})"; }
        }
    }
}
