using System.Text.Json.Serialization;
using MediaScout.MetadataService.OpenSubtitles.Serialization;

namespace MediaScout.MetadataService.OpenSubtitles.Model
{
    public class LoginResponse
    {
        public string? Token { get; set; }
        public string? BaseUrl { get; set; }
        // The API returns the HTTP status as a JSON number (200), not a string.
        [JsonConverter(typeof(FlexibleStringConverter))]
        public string? Status { get; set; }
        public LoginUser? User { get; set; }
    }

    public class LoginUser
    {
        public long UserId { get; set; }
        public int AllowedDownloads { get; set; }
        public string? Level { get; set; }
        public bool Vip { get; set; }
    }
}
