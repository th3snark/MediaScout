using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Trailer
    {
        public long Id { get; set; }
        public string? Language { get; set; }
        public string? Name { get; set; }
        public string? Url { get; set; }
        public int? Runtime { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Trailer)}: {Id}, {Name}, {Url}"; }
        }
    }
}
