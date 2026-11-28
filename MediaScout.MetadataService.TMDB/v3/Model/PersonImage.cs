using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class PersonImage
    {
        public string? FilePath { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(PersonImage)}: {FilePath} ({Width}x{Height})"; }
        }
    }
}
