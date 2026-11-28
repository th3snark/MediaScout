using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class RemoteId
    {
        public string? Id { get; set; }
        public int Type { get; set; }
        public string? SourceName { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(RemoteId)}: {Id}, {Type}, ({SourceName})"; }
        }
    }
}
