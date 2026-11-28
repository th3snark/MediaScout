using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Series
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public string? Image { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public IEnumerable<Alias>? Aliases { get; set; }
        public string? FirstAired { get; set; }
        public string? LastAired { get; set; }
        public string? NextAired { get; set; }
        public float? Score { get; set; }
        public Status? Status { get; set; }
        public string? OriginalCountry { get; set; }
        public string? OriginalLanguage { get; set; }
        public int DefaultSeasonType { get; set; }
        public bool IsOrderRandomized { get; set; }
        public string? LastUpdated { get; set; }
        public int? AverageRuntime { get; set; }
        public string? Country { get; set; }
        public IEnumerable<Episode>? Episodes { get; set; }
        public string? Year { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Series)}: {Id}, {Name} ({FirstAired})"; }
        }
    }
}
