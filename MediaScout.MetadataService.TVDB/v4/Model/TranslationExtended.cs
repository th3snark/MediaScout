using System.Collections.Generic;

namespace MediaScout.MetadataService.TVDB.v4.Model
{
    public class TranslationExtended
    {
        public IEnumerable<Translation>? NameTranslations { get; set; }
        public IEnumerable<Translation>? OverviewTranslations { get; set; }
        public IEnumerable<string>? Alias { get; set; }
    }
}
