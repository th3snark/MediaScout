using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.OpenSubtitles.Model;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.OpenSubtitles
{
    public interface IOpenSubtitlesMetadataService : IMetadataServiceInformation
    {
        Task<LoginResponse> LoginAsync(string username, string password);

        Task<string?> RefreshTokenAsync();

        Task LogoutAsync(CancellationToken cancellationToken = default);

        Task<SubtitleSearchResponse> SearchSubtitlesAsync(SubtitleSearchQuery query, CancellationToken cancellationToken = default);

        Task<SubtitleDownloadResponse> DownloadSubtitleAsync(long fileId, CancellationToken cancellationToken = default);

        // Fetches the actual subtitle file bytes from a DownloadSubtitleAsync response's Link -
        // DownloadSubtitleAsync only resolves that short-lived, quota-consuming download URL, it never
        // reads the file content itself.
        Task<byte[]> DownloadSubtitleContentAsync(string link, CancellationToken cancellationToken = default);

        // Account/quota info - never cached, since remaining_downloads changes with every download.
        Task<UserInfo> GetUserInfoAsync(CancellationToken cancellationToken = default);

        // /discover/* return the same JSON:API shape as /subtitles search, so these reuse
        // SubtitleSearchResponse directly rather than introducing parallel DTOs.
        Task<SubtitleSearchResponse> GetPopularSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default);
        Task<SubtitleSearchResponse> GetLatestSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default);
        Task<SubtitleSearchResponse> GetMostDownloadedSubtitlesAsync(string? languages = null, string? type = null, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<SubtitleComment>> GetSubtitleCommentsAsync(long subtitleId, CancellationToken cancellationToken = default);

        // Near-static reference data - cached like ordinary search results.
        Task<IReadOnlyList<LanguageInfo>> GetLanguagesAsync(CancellationToken cancellationToken = default);
        Task<SubtitleFormats> GetFormatsAsync(CancellationToken cancellationToken = default);

        // Title lookup (distinct from subtitle search) - GET /features.
        Task<IReadOnlyList<FeatureSearchResult>> SearchFeaturesAsync(string query, string? type = null, int? year = null, CancellationToken cancellationToken = default);
    }
}
