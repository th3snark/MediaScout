using Velopack;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Centralizes the Velopack web update feed. Points at the public custom domain the
    /// mediascout-releases R2 bucket is served from (also used by website/worker/index.js
    /// for the download site's own "latest version" API), which the release publishing
    /// workflow keeps populated with releases.win.json and the packaged assets it references.
    /// No explicit channel: vpk pack isn't passed --channel, so it defaults to "win", and
    /// UpdateManager defaults to the same channel when none is set.
    /// </summary>
    public static class UpdateHelper
    {
        public const string UpdateFeedUrl = "https://downloads.mediascout.e2e4.co.uk";

        public static UpdateManager CreateUpdateManager() => new(UpdateFeedUrl);
    }
}
