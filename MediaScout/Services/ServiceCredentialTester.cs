using System.Threading.Tasks;
using MediaScout.Helpers;
using MediaScout.ViewModels.Settings;

namespace MediaScout.Services
{
    /// <summary>The real thing: each credential is tried against its own service over the network.</summary>
    public sealed class ServiceCredentialTester : IServiceCredentialTester
    {
        public Task<(bool Success, string Message)> TestTMDBAsync(string authToken) => ServiceAuthTestHelper.TestTMDBAsync(authToken);

        public Task<(bool Success, string Message)> TestTVDBAsync(string apiKey, string pin) => ServiceAuthTestHelper.TestTVDBAsync(apiKey, pin);

        public Task<(bool Success, string Message)> TestOpenSubtitlesAsync(string username, string password) => ServiceAuthTestHelper.TestOpenSubtitlesAsync(username, password);
    }
}
