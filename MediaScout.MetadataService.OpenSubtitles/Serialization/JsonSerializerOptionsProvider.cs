using System.Text.Json;

namespace MediaScout.MetadataService.OpenSubtitles.Serialization
{
    internal static class JsonSerializerOptionsProvider
    {
        private static JsonSerializerOptions? _options;

        public static JsonSerializerOptions Options
        {
            get
            {
                if (_options == null)
                {
                    _options = new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                        PropertyNameCaseInsensitive = true,
                    };
                }

                return _options;
            }
        }
    }
}
