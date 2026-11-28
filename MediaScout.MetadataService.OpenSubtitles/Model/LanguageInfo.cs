namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // One entry in GET /infos/languages' data[].
    public class LanguageInfo
    {
        public string? Code { get; set; }
        public string? Language { get; set; }
    }
}
