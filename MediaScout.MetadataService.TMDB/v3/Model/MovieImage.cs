using System.Diagnostics;

namespace MediaScout.MetadataService.TMDB.v3.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class MovieImage
    {
        public string? FilePath { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string? Iso639_1 { get; set; }
        public double VoteAverage { get; set; }
        public int VoteCount { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(MovieImage)}: {FilePath} ({Width}x{Height})"; }
        }
    }
}
