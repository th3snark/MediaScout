using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class CastMember
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Character { get; set; }
        public int Order { get; set; }
        public string? ProfilePath { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(CastMember)}: {Id}, {Name} as {Character}"; }
        }
    }
}
