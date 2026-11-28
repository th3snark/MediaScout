using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Serialization
{
    // OpenSubtitles' API is inconsistent about whether flag-shaped fields (from_trusted, hd,
    // hearing_impaired, etc.) come back as a JSON bool, a 0/1 number, or a "0"/"1" string - a real,
    // observed API quirk (SubtitleAttributes.FromTrusted has been seen returned as something other
    // than a JSON bool live), the same class of inconsistency FlexibleStringConverter already
    // tolerates for ID fields. Tolerates all three shapes and a missing/null value defaults to false.
    internal sealed class FlexibleBooleanConverter : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.True:
                    return true;
                case JsonTokenType.False:
                    return false;
                case JsonTokenType.Number:
                    return reader.TryGetInt64(out long longValue) ? longValue != 0 : reader.GetDouble() != 0;
                case JsonTokenType.String:
                    string? stringValue = reader.GetString();
                    return string.Equals(stringValue, "true", StringComparison.OrdinalIgnoreCase) || stringValue == "1";
                case JsonTokenType.Null:
                    return false;
                default:
                    throw new JsonException($"Unexpected token {reader.TokenType} when reading a flexible boolean value.");
            }
        }

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options)
        {
            writer.WriteBooleanValue(value);
        }
    }
}
