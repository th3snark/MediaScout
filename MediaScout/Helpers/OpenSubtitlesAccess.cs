using System.Linq;
using System.Reflection;

namespace MediaScout.Helpers
{
    /// <summary>
    /// How MediaScout reaches OpenSubtitles. Their terms ask for one API key per application, and for each person to sign in
    /// with their own OpenSubtitles account so downloads count against that person's quota. So the key is built into the
    /// application and the user enters a username and password, never a key.
    /// </summary>
    public static class OpenSubtitlesAccess
    {
        public const string SiteUrl = "https://www.opensubtitles.com";

        public const string SignUpUrl = "https://www.opensubtitles.com/en/users/sign_up";

        /// <summary>The credit their terms require wherever subtitles are searched or picked; the site name is the link.</summary>
        public const string CreditPrefix = "Subtitles provided by ";

        public const string CreditLinkText = "OpenSubtitles.com";

        /// <summary>
        /// The application key to use: a developer's own (from user-secrets) when one is set, otherwise the one built into this
        /// release. A configuration placeholder counts as not set. Empty when neither exists, as in a build from source.
        /// </summary>
        public static string ResolveApplicationKey(string? configured)
        {
            if (HasKey(configured))
            {
                return configured!.Trim();
            }

            return BuiltInKey;
        }

        // Compiled in by MediaScout.csproj from the MEDIASCOUT_OPENSUBTITLES_KEY environment variable of the build; empty when there was none.
        private static string BuiltInKey { get; } =
            typeof(OpenSubtitlesAccess).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == "OpenSubtitlesApplicationKey")?.Value ?? string.Empty;

        /// <summary>The key in use, set at start-up from <see cref="ResolveApplicationKey"/>.</summary>
        public static string ApplicationKey { get; set; } = BuiltInKey;

        /// <summary>
        /// False when this build has no application key (one built from source), so external subtitles cannot work. True by
        /// default so tests with faked services are not affected; start-up sets it from the key it resolved.
        /// </summary>
        public static bool Available { get; set; } = true;

        public static bool HasKey(string? key) =>
            !string.IsNullOrWhiteSpace(key) && !key.Equals("USER-SECRET", System.StringComparison.OrdinalIgnoreCase);
    }
}
