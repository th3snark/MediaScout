using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Validates a just-typed TMDB/TVDB/OpenSubtitles credential with a direct, throwaway HttpClient
    /// call - deliberately not the DI-registered typed clients (MediaScout.MetadataService.*), which
    /// are built once at host-startup from whatever was configured then and can't reflect a value the
    /// user is still editing in the Settings dialog or first-run wizard without an app restart. Each
    /// request shape mirrors what the corresponding MetadataService project actually sends, so a
    /// pass/fail here matches what the real service call would do.
    /// </summary>
    public static class ServiceAuthTestHelper
    {
        private static readonly string UserAgent = $"MediaScout v{typeof(ServiceAuthTestHelper).Assembly.GetName().Version}";

        public static async Task<(bool Success, string Message)> TestTMDBAsync(string authToken)
        {
            if (string.IsNullOrWhiteSpace(authToken))
            {
                return (false, "Enter a token first.");
            }

            using var client = new HttpClient { BaseAddress = new Uri("https://api.themoviedb.org/") };
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authToken);

            try
            {
                var response = await client.GetAsync("3/authentication");
                var body = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    using var document = JsonDocument.Parse(body);
                    bool ok = document.RootElement.TryGetProperty("success", out var successProperty) && successProperty.GetBoolean();
                    return ok ? (true, "Valid.") : (false, "TMDB rejected the token.");
                }

                return (false, $"HTTP {(int)response.StatusCode}: token not accepted.");
            }
            catch (Exception exception)
            {
                return (false, $"Request failed: {exception.Message}");
            }
        }

        public static async Task<(bool Success, string Message)> TestTVDBAsync(string apiKey, string pin)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return (false, "Enter an API key first.");
            }

            using var client = new HttpClient { BaseAddress = new Uri("https://api4.thetvdb.com/") };
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));

            var content = new StringContent(
                JsonSerializer.Serialize(new { apikey = apiKey, pin }),
                Encoding.UTF8,
                MediaTypeNames.Application.Json);

            try
            {
                var response = await client.PostAsync("v4/login", content);
                var body = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    using var document = JsonDocument.Parse(body);
                    bool hasToken = document.RootElement.TryGetProperty("data", out var data)
                        && data.TryGetProperty("token", out var token)
                        && !string.IsNullOrEmpty(token.GetString());
                    return hasToken ? (true, "Valid.") : (false, "TVDB did not return a token.");
                }

                return (false, $"HTTP {(int)response.StatusCode}: key/pin not accepted.");
            }
            catch (Exception exception)
            {
                return (false, $"Request failed: {exception.Message}");
            }
        }

        public static async Task<(bool Success, string Message)> TestOpenSubtitlesAsync(string username, string password)
        {
            if (!OpenSubtitlesAccess.Available)
            {
                return (false, "This build has no OpenSubtitles application key, so external subtitles are not available.");
            }

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            {
                return (false, "Enter your OpenSubtitles username and password first.");
            }

            using var client = new HttpClient { BaseAddress = new Uri("https://api.opensubtitles.com/api/v1/") };
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json));
            client.DefaultRequestHeaders.Add("Api-Key", OpenSubtitlesAccess.ApplicationKey);
            client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);

            try
            {
                // Signing in does not count against the account's download quota.
                using var content = new StringContent(
                    JsonSerializer.Serialize(new { username, password }),
                    Encoding.UTF8,
                    MediaTypeNames.Application.Json);
                var response = await client.PostAsync("login", content);

                if (response.IsSuccessStatusCode)
                {
                    return (true, "Signed in.");
                }

                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
                {
                    return (false, $"HTTP {(int)response.StatusCode}: username or password not accepted.");
                }

                return (false, $"HTTP {(int)response.StatusCode}: unexpected response.");
            }
            catch (Exception exception)
            {
                return (false, $"Request failed: {exception.Message}");
            }
        }
    }
}
