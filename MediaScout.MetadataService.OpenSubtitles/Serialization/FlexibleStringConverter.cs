using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Serialization
{
    // OpenSubtitles' API is inconsistent about whether ID-shaped fields come back as a JSON string or
    // a JSON number - a real, observed API quirk (feature_details.imdb_id has been seen returned as a
    // raw number), not a client bug. Tolerates either shape and always exposes it as a string,
    // matching every other ID field in this library (e.g. SubtitleSearchQuery.ImdbId/TmdbId).
    internal sealed class FlexibleStringConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.String:
                    return reader.GetString();
                case JsonTokenType.Number:
                    return reader.TryGetInt64(out long longValue)
                       ? longValue.ToString(CultureInfo.InvariantCulture)
                       : reader.GetDouble().ToString(CultureInfo.InvariantCulture);
                case JsonTokenType.Null:
                    return null;
                default:
                    throw new JsonException($"Unexpected token {reader.TokenType} when reading a flexible string value.");
            }
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value == null)
            {
                writer.WriteNullValue();
            }
            else
            {
                writer.WriteStringValue(value);
            }
        }
    }
}
