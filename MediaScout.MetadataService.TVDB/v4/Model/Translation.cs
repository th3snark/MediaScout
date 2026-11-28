using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Translation
    {
        public IEnumerable<string>? Aliases { get; set; }
        public bool IsAlias { get; set; }
        public bool IsPrimary { get; set; }
        public string? Language { get; set; }
        public string? Name { get; set; }
        public string? Overview { get; set; }

        // Only populated for movie translations per the spec; always null for this TV-only client.
        public string? Tagline { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Translation)}: {Language}, {Name}, {Overview}"; }
        }
    }
}
