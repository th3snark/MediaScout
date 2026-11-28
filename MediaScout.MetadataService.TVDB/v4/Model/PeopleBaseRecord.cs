using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class PeopleBaseRecord
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Image { get; set; }
        public string? LastUpdated { get; set; }
        public long? Score { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public IEnumerable<Alias>? Aliases { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(PeopleBaseRecord)}: {Id}, {Name}"; }
        }
    }
}
