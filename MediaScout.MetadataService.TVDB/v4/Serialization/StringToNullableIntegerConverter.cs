using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TVDB.v4.Serialization
{
    public class StringToNullableIntegerConverter : JsonConverter<int?>
    {
        public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return null;
            }

            if (reader.TokenType == JsonTokenType.Number)
            {
                if (reader.TryGetInt32(out var value))
                {
                    return value;
                }

                // A number that doesn't fit an int32 (overflow, or a non-integer number) is schema
                // drift, not "absent" - surface it rather than silently becoming null.
                throw new JsonException("Expected a JSON number that fits Int32, but the value did not fit or was not an integer.");
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                string? text = reader.GetString();
                if (string.IsNullOrEmpty(text))
                {
                    return null;
                }

                if (int.TryParse(text, out var value))
                {
                    return value;
                }

                // A non-empty string that isn't a valid integer is schema drift, not "absent".
                throw new JsonException($"Expected a numeric string but got \"{text}\".");
            }

            // Any other token type (object/array/bool) is schema drift, not "absent".
            throw new JsonException($"Expected a JSON number, numeric string, or null, but got {reader.TokenType}.");
        }

        public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
        {
            if (value.HasValue)
            {
                writer.WriteNumberValue(value.Value);
            }
            else
            {
                writer.WriteNullValue();
            }
        }
    }
}
