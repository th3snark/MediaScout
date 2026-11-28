using MediaScout.MetadataService.Common;
using System.Threading.Tasks;

namespace MediaScout.MetadataService.TVDB.v4
{
    public class TVDBMetadataServiceContext
    {
        public string? AuthToken { get; set; }

        // Same rationale as TMDBMetadataServiceContext.ImageConfiguration: TVDBMetadataService is
        // registered as a transient typed client, so this live, infrequent "what's the latest
        // published API spec version" check is cached on the singleton context instead, guarded by
        // its own lock.
        public Task<ApiSpecVersionInfo>? LatestApiSpecVersion { get; set; }
        public readonly object LatestApiSpecVersionLock = new();
    }
}
