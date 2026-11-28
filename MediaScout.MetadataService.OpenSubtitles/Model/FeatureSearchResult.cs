namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // One entry in GET /features' data[].
    public class FeatureSearchResult
    {
        public string? Id { get; set; }
        public string? Type { get; set; }
        public FeatureSearchAttributes? Attributes { get; set; }
    }
}
