using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Country
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? ShortCode { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Country)}: {Id}, {Name}"; }
        }
    }
}
