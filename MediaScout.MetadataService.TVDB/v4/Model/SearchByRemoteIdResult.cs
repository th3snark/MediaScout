using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class SearchByRemoteIdResult
    {
        public Series? Series { get; set; }
        public PeopleBaseRecord? People { get; set; }
        public Movie? Movie { get; set; }
        public Episode? Episode { get; set; }
        public Company? Company { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(SearchByRemoteIdResult)}: {Series?.Name}{Movie?.Name}{People?.Name}"; }
        }
    }
}
