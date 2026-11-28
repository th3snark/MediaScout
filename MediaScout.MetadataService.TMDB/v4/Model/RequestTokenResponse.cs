using System.Text.Json.Serialization;

namespace MediaScout.MetadataService.TMDB.v4.Model
{
    // POST /4/auth/request_token response.
    internal class RequestTokenResponse
    {
        [JsonPropertyName("request_token")]
        public string? RequestToken { get; set; }

        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}
