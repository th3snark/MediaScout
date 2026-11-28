using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AwardExtendedRecord
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public long? Score { get; set; }
        public IEnumerable<AwardCategoryBaseRecord>? Categories { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AwardExtendedRecord)}: {Id}, {Name}"; }
        }
    }
}
