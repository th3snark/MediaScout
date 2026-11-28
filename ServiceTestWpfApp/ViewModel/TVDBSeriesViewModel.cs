using System;
using System.Diagnostics;

namespace ServiceTestWpfApp.ViewModel
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class TVDBSeriesViewModel
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Overview { get; set; }
        public DateTime? FirstAired { get; set; }
        public string? Image { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(TVDBSeriesViewModel)}: {Id}, {Name} ({FirstAired:yyyy})"; }
        }
    }
}
