using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AwardBaseRecord
    {
        public int Id { get; set; }
        public string? Name { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AwardBaseRecord)}: {Id}, {Name}"; }
        }
    }
}
