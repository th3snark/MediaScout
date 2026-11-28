namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // A handful of endpoints (user info, languages, formats, comments, features) wrap their
    // payload in a bare {"data": ...} envelope with no pagination fields - unlike SubtitleSearchResponse,
    // which has its own page/total_count/total_pages shape. T is the raw or list payload type.
    internal class DataEnvelope<T>
    {
        public T? Data { get; set; }
    }
}
