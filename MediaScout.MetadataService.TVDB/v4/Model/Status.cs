using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Status
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? RecordType { get; set; }
        public bool KeepUpdated { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Status)}: {Id}, {Name}, {Name}. {RecordType}, {KeepUpdated}"; }
        }
    }
}
