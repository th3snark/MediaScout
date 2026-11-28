using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class CompanyRelationShip
    {
        public int? Id { get; set; }
        public string? TypeName { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(CompanyRelationShip)}: {Id}, {TypeName}"; }
        }
    }
}
