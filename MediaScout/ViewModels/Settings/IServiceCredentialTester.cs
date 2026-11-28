using System.Threading.Tasks;

namespace MediaScout.ViewModels.Settings
{
    /// <summary>Tries a credential against its service, so the Service Authentication panel's Test buttons can be exercised without the network.</summary>
    public interface IServiceCredentialTester
    {
        Task<(bool Success, string Message)> TestTMDBAsync(string authToken);

        Task<(bool Success, string Message)> TestTVDBAsync(string apiKey, string pin);

        Task<(bool Success, string Message)> TestOpenSubtitlesAsync(string username, string password);
    }
}
