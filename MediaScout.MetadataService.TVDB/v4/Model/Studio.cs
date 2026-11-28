using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Studio
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public int? ParentStudio { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Studio)}: {Id}, {Name}"; }
        }
    }
}
