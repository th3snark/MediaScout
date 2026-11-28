using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SeasonType
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? AlternateName { get; set; }
        public string? Type { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SeasonType)}: {Id}, {Name}, {Type}"; }
        }
    }
}
