using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Genre
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Genre)}: {Id}, {Name}, {Slug}"; }
        }
    }
}
