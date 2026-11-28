using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class List
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Overview { get; set; }
        public string? Url { get; set; }
        public bool IsOfficial { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public IEnumerable<Alias>? Aliases { get; set; }
        public string? Image { get; set; }
        public bool ImageIsFallback { get; set; }
        public IEnumerable<RemoteId>? RemoteIds { get; set; }
        public IEnumerable<TagOption>? Tags { get; set; }
        public int? Score { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(List)}: {Id}, {Name}"; }
        }
    }
}
