using System.Text.Json.Serialization;
using MediaScout.MetadataService.OpenSubtitles.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    public class FeatureDetails
    {
        public long? FeatureId { get; set; }
        public string? FeatureType { get; set; }
        public int? Year { get; set; }
        public string? Title { get; set; }
        public string? MovieName { get; set; }

        // OpenSubtitles has been observed returning these as raw JSON numbers here despite being
        // strings everywhere else this library sends/reads an imdb_id/tmdb_id - see
        // FlexibleStringConverter.
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string? ImdbId { get; set; }

        [JsonConverter(typeof(FlexibleStringConverter))]
        public string? TmdbId { get; set; }
    }
}
