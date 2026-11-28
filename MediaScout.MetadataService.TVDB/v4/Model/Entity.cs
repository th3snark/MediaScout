using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Entity
    {
        public int? MovieId { get; set; }
        public int? SeriesId { get; set; }
        public long Order { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Entity)}: movie={MovieId}, series={SeriesId}"; }
        }
    }
}
