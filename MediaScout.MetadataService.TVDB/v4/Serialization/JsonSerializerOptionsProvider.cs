using System.Text.Json;

namespace MediaScout.MetadataService.TVDB.v4.Serialization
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
                    var options = new JsonSerializerOptions
                    {
                        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                        PropertyNameCaseInsensitive = true,
                    };

                    options.Converters.Add(new StringToNullableIntegerConverter());

                    _options = options;
                }

                return _options;
            }
        }

    }
}
