using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Release
    {
        public string? Country { get; set; }
        public string? Date { get; set; }
        public string? Detail { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Release)}: {Country}, {Date}"; }
        }
    }
}
