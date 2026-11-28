using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class ParentCompany
    {
        public int? Id { get; set; }
        public string? Name { get; set; }
        public CompanyRelationShip? Relation { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(ParentCompany)}: {Id}, {Name}"; }
        }
    }
}
