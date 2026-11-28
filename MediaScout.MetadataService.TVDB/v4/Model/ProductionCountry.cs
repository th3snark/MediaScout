using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class ProductionCountry
    {
        public long Id { get; set; }
        public string? Country { get; set; }
        public string? Name { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(ProductionCountry)}: {Id}, {Country}"; }
        }
    }
}
