using System;
using System.Diagnostics;

namespace ServiceTestWpfApp.ViewModel
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVDBEpisodeViewModel
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public DateTime? Aired { get; set; }
        public string? Image { get; set; }
        public int Number { get; set; }
        public int SeasonNumber { get; set; }
        public string? Overview { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVDBEpisodeViewModel)}: {Id}, s{SeasonNumber}e{Number} {Name} ({Aired})"; }
        }
    }
}
