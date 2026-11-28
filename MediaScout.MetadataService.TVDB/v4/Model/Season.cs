using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Season
    {
        public long Id { get; set; }
        public long SeriesId { get; set; }
        public SeasonType? Type { get; set; }
        public string? Name { get; set; }
        public int Number { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public string? Image { get; set; }
        public int? ImageType { get; set; }
        public Companies? Companies { get; set; }
        public string? LastUpdated { get; set; }
        public string? Year { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Season)}: {Id}, s{SeriesId}"; }
        }
    }
}
