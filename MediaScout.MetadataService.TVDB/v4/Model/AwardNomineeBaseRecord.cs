using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AwardNomineeBaseRecord
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Category { get; set; }
        public string? Details { get; set; }
        public bool IsWinner { get; set; }
        public string? Year { get; set; }
        public Character? Character { get; set; }
        public Episode? Episode { get; set; }
        public Series? Series { get; set; }
        public Movie? Movie { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AwardNomineeBaseRecord)}: {Id}, {Name} ({Category})"; }
        }
    }
}
