using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class CompanyType
    {
        public int CompanyTypeId { get; set; }
        public string? CompanyTypeName { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(CompanyType)}: {CompanyTypeId}, {CompanyTypeName}"; }
        }
    }
}
