using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediaScout.MetadataService.TMDB.SmokeTests
{
    /// <summary>
    /// Bootstraps a real DI container against the live TMDB v3 API, reading the API key
    /// from user secrets (see CLAUDE.md for the `dotnet user-secrets set` command).
    /// </summary>
    public sealed class TMDBSmokeTestFixture
    {
        public IConfiguration Configuration { get; }
        public ITMDBMetadataService Service { get; }

        public TMDBSmokeTestFixture()
        {
            Configuration = new ConfigurationBuilder()
               .AddUserSecrets(assembly: typeof(TMDBSmokeTestFixture).Assembly)
               .Build();

            var services = new ServiceCollection();

            services.AddLogging(configure => configure.AddConsole());
            services.AddSingleton(Configuration);

            services.AddTMDBMetadataService();

            var provider = services.BuildServiceProvider();

            Service = provider.GetRequiredService<ITMDBMetadataService>();
        }

        // TMDBMetadataService's 401-retry policy authenticates via a Bearer token read from
        // "Services:TMDBServiceSettingsV3:AuthToken", the only TMDB key it needs - see MediaScout.MetadataService.TMDB/v3/DependencyInjection/IServiceCollectionExtensions.cs.
        public bool HasApiKey => IsConfigured(Configuration["Services:TMDBServiceSettingsV3:AuthToken"]);

        private static bool IsConfigured(string? value) => !string.IsNullOrWhiteSpace(value) && value != "USER-SECRET";
    }
}
