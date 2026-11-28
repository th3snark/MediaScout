using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class PeopleExtendedRecord : PeopleBaseRecord
    {
        public string? Slug { get; set; }
        public string? Birth { get; set; }
        public string? BirthPlace { get; set; }
        public string? Death { get; set; }
        public int? Gender { get; set; }
        public IEnumerable<AwardBaseRecord>? Awards { get; set; }
        public IEnumerable<Biography>? Biographies { get; set; }
        public IEnumerable<Character>? Characters { get; set; }
        public IEnumerable<Race>? Races { get; set; }
        public IEnumerable<RemoteId>? RemoteIds { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public TranslationExtended? Translations { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(PeopleExtendedRecord)}: {Id}, {Name}"; }
        }
    }
}
