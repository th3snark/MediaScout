using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using MediaScout.MetadataService.OpenSubtitles.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    public class SubtitleAttributes
    {
        public string? SubtitleId { get; set; }
        public string? Language { get; set; }
        public int DownloadCount { get; set; }

        // OpenSubtitles has been observed returning these flag fields as something other than a JSON
        // bool (e.g. from_trusted seen live as a non-bool token) - see FlexibleBooleanConverter.
        // Applied to all six rather than just the one observed field, since this is the same
        // inconsistent-typing quirk already confirmed for ID fields via FlexibleStringConverter.
        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool HearingImpaired { get; set; }

        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool Hd { get; set; }

        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool FromTrusted { get; set; }

        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool ForeignPartsOnly { get; set; }

        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool AiTranslated { get; set; }

        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool MachineTranslated { get; set; }

        // True when this result was matched against the moviehash sent on the request - a guarantee
        // of frame-accurate sync with that exact file, not just a same-title heuristic. See
        // SubtitleSelectionHelper.SelectBestMatch.
        // Explicit [JsonPropertyName] required: OpenSubtitles treats "moviehash" as one word in its
        // API surface (the request query parameter is literally "moviehash" - see
        // OpenSubtitlesMetadataService.SearchSubtitlesAsync), so the response field is
        // "moviehash_match". The global SnakeCaseLower naming policy would otherwise derive
        // "movie_hash_match" from this property's PascalCase name, silently failing to bind to the
        // real field and leaving this permanently false - confirmed as the cause of "Matches File"/
        // the auto-select hash-match ranking never firing even for a byte-identical download.
        [JsonPropertyName("moviehash_match")]
        [JsonConverter(typeof(FlexibleBooleanConverter))]
        public bool MovieHashMatch { get; set; }

        // The frame rate this subtitle was authored against - compared against the local file's own
        // probed frame rate as a sync-relevant tiebreak when no moviehash match exists.
        public double? Fps { get; set; }
        public DateTimeOffset? UploadDate { get; set; }
        public string? Release { get; set; }
        public string? Comments { get; set; }
        public string? Url { get; set; }
        public SubtitleUploader? Uploader { get; set; }
        public FeatureDetails? FeatureDetails { get; set; }
        public List<SubtitleFile>? Files { get; set; }
    }
}
