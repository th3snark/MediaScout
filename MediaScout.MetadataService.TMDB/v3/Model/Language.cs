using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Language
    {
        public string? ISO_639_1 { get; set; }
        public string? Name { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Language)}: {ISO_639_1}, {Name}"; }
        }
    }
}
