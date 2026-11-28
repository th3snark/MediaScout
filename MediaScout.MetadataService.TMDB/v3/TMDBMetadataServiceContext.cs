using MediaScout.MetadataService.Common;
using MediaScout.MetadataService.TMDB.v3.Model;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TMDB.v3
{
    public class TMDBMetadataServiceContext
    {
        public string? AuthToken { get; set; }

        // TMDBMetadataService is registered as a transient typed client, so the /configuration
        // fetch is cached here on the singleton context instead, guarded by ImageConfigurationLock.
        public Task<ImagesConfiguration>? ImageConfiguration { get; set; }
        public readonly object ImageConfigurationLock = new();

        // Same rationale as ImageConfiguration above: this live, infrequent "what's the latest
        // published API spec version" check is cached on the singleton context instead, guarded by
        // its own lock.
        public Task<ApiSpecVersionInfo>? LatestApiSpecVersion { get; set; }
        public readonly object LatestApiSpecVersionLock = new();
    }
}
