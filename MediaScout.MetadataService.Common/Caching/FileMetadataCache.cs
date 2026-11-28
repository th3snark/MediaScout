using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaScout.MetadataService.Common.Caching
{
    // A minimal, content-agnostic file-backed cache. It knows nothing about JSON vs XML or about
    // any particular metadata service - callers pass a cache key (a relative file name under the
    // configured root) and a max age; this class only answers "is there a fresh file for this key?"
    // and "persist this string for this key". Shared by TMDB and TVDB so both services apply the
    // exact same freshness-check/read/write policy.
    public sealed class FileMetadataCache
    {
        private readonly string _rootDirectory;
        private readonly ILogger _logger;

        public FileMetadataCache(string rootDirectory, ILogger? logger = null)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
            {
                throw new ArgumentException("Root directory must be provided.", nameof(rootDirectory));
            }

            _rootDirectory = rootDirectory;
            _logger = logger ?? NullLogger.Instance;
        }

        public async Task<string?> GetIfFreshAsync(string cacheKey, TimeSpan maxAge, CancellationToken cancellationToken = default)
        {
            if (maxAge <= TimeSpan.Zero)
            {
                return null;
            }

            string path = ResolvePath(cacheKey);
            if (!File.Exists(path))
            {
                return null;
            }

            if (DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > maxAge)
            {
                return null;
            }

            try
            {
                return await File.ReadAllTextAsync(path, cancellationToken);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Corrupt or locked cache file - treat as a miss, caller will re-fetch live.
                _logger.LogWarning(ex, "Cache read failed for \"{CacheKey}\"; treating as a miss.", cacheKey);
                return null;
            }
        }

        public async Task SaveAsync(string cacheKey, string content, CancellationToken cancellationToken = default)
        {
            string path = ResolvePath(cacheKey);
            try
            {
                Directory.CreateDirectory(_rootDirectory);

                // Write beside the target and move into place, so a reader (or a crash) never sees a half-written file.
                string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
                try
                {
                    await File.WriteAllTextAsync(tempPath, content, cancellationToken);
                    File.Move(tempPath, path, overwrite: true);
                }
                catch
                {
                    try { File.Delete(tempPath); } catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
                    throw;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A cache-write failure must never fail a call whose live fetch already succeeded.
                _logger.LogWarning(ex, "Cache write failed for \"{CacheKey}\".", cacheKey);
            }
        }

        private string ResolvePath(string cacheKey) => Path.Combine(_rootDirectory, cacheKey);
    }
}
