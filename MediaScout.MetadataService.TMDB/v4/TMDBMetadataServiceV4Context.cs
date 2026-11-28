namespace MediaScout.MetadataService.TMDB.v4
{
    public class TMDBMetadataServiceV4Context
    {
        // The static TMDB v4 "read access token", shared with v3 - see
        // Services:TMDBServiceSettingsV3:AuthToken (the same non-expiring token authenticates every
        // Bearer-protected TMDB call regardless of API version). Set by the 401-retry policy.
        public string? AuthToken { get; set; }

        // Populated via ITMDBMetadataServiceV4.SetUserAccessToken(...) after the 3-legged auth flow
        // completes (or restored from wherever a consumer persisted it) - required for any
        // list-write call. Not read from IOptions/config: this is a per-user runtime credential,
        // not an app-level secret.
        public string? UserAccessToken { get; set; }
        public string? UserAccountId { get; set; }
    }
}
