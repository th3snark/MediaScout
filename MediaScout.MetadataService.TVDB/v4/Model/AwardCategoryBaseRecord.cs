using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AwardCategoryBaseRecord
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public bool AllowCoNominees { get; set; }
        public bool ForMovies { get; set; }
        public bool ForSeries { get; set; }
        public AwardBaseRecord? Award { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AwardCategoryBaseRecord)}: {Id}, {Name}"; }
        }
    }
}
