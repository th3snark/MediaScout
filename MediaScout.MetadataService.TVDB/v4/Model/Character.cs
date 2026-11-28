using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Character
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public long PeopleId { get; set; }
        public long? SeriesId { get; set; }
        public long? MovieId { get; set; }
        public long? EpisodeId { get; set; }
        public int Type { get; set; }
        public string? Image { get; set; }
        public string? PersonImgURL { get; set; }
        public int Sort { get; set; }
        public bool IsFeatured { get; set; }
        public string? Url { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public IEnumerable<Alias>? Aliases { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }
        public string? PeopleType { get; set; }
        public string? PersonName { get; set; }
        public RecordInfo? Episode { get; set; }
        public RecordInfo? Movie { get; set; }
        public RecordInfo? Series { get; set; }


        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Character)}: {Id}, {Name}"; }
        }
    }
}
