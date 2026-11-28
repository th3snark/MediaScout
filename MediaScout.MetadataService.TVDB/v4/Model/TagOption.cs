using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TagOption
    {
        public string? HelpText { get; set; }
        public long Id { get; set; }
        public string? Name { get; set; }
        public long Tag { get; set; }
        public string? TagName { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TagOption)}: {Id}, {Name} ({TagName})"; }
        }
    }
}
