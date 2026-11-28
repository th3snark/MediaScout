using System.Collections.Generic;
using System.Diagnostics;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    [DebuggerDisplay("{DebuggerDisplay,nq}")]
    public class Company
    {
        public long Id { get; set; }
        public string? Name { get; set; }
        public string? Slug { get; set; }
        public IEnumerable<string>? NameTranslations { get; set; }
        public IEnumerable<string>? OverviewTranslations { get; set; }
        public IEnumerable<Alias>? Aliases { get; set; }
        public string? Country { get; set; }
        public int? PrimaryCompanyType { get; set; }
        public string? ActiveDate { get; set; }
        public string? InActiveDate { get; set; }
        public ParentCompany? ParentCompany { get; set; }
        public IEnumerable<TagOption>? TagOptions { get; set; }

        [DebuggerBrowsable(DebuggerBrowsableState.Never)]
        private string DebuggerDisplay
        {
            get { return $"{nameof(Company)}: {Id}, {Name}"; }
        }
    }
}
