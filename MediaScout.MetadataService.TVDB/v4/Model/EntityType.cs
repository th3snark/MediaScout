using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class EntityType
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public bool HasSpecials { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(EntityType)}: {Id}, {Name}"; }
        }
    }
}
