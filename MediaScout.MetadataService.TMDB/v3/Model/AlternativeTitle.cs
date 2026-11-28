using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class AlternativeTitle
    {
        public string? ISO_3166_1 { get; set; }
        public string? Title { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(AlternativeTitle)}: {ISO_3166_1}, {Title}"; }
        }
    }
}
