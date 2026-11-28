using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class UserInfo
    {
        public long Id { get; set; }
        public string? Language { get; set; }
        public string? Name { get; set; }
        public string? Type { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(UserInfo)}: {Id}, {Name}"; }
        }
    }
}
