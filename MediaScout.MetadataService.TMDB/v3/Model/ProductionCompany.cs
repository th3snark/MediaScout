using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class ProductionCompany
    {
        public int Id { get; set; }
        public string? LogoPath { get; set; }
        public string? Name { get; set; }
        public string? OriginCountry { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(ProductionCompany)}: {Id}, {Name}"; }
        }
    }
}
