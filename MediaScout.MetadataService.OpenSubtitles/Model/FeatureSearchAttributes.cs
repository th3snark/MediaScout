using System.Collections.Generic;
using System.Text.Json.Serialization;
using MediaScout.MetadataService.OpenSubtitles.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    // The "attributes" object of a GET /features result - distinct from FeatureDetails, which
    // models the smaller feature_details object nested inside a subtitle search result.
    public class FeatureSearchAttributes
    {
        public string? Title { get; set; }
        public string? OriginalTitle { get; set; }
        public int? Year { get; set; }

        // Same observed API inconsistency as FeatureDetails.ImdbId/TmdbId - see
        // FlexibleStringConverter.
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string? ImdbId { get; set; }

        [JsonConverter(typeof(FlexibleStringConverter))]
        public string? TmdbId { get; set; }

        public List<string>? TitleAka { get; set; }
    }
}
