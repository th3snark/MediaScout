using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TVDBv4 = MediaScout.MetadataService.TVDB.v4;

namespace MediaScout.MetadataService.TVDB.SmokeTests
{
    /// <summary>
    /// Bootstraps a real DI container against the live TVDB v4 API, the same way
    /// BasicTest/Program.cs used to, reading API keys from user secrets.
    /// </summary>
    public sealed class TVDBSmokeTestFixture
    {
        public IConfiguration Configuration { get; }
        public TVDBv4.ITVDBMetadataService V4 { get; }

        public TVDBSmokeTestFixture()
        {
            Configuration = new ConfigurationBuilder()
               .AddUserSecrets(assembly: typeof(TVDBSmokeTestFixture).Assembly)
               .Build();

            var services = new ServiceCollection();

            services.AddLogging(configure => configure.AddConsole());
            services.AddSingleton(Configuration);

            services.AddTVDBMetadataServiceV4(options =>
            {
                options.ApiKey = Configuration["Services:TVDBServiceSettingsV4:ApiKey"];
                options.Pin = Configuration["Services:TVDBServiceSettingsV4:Pin"];
            });

            var provider = services.BuildServiceProvider();

            V4 = provider.GetRequiredService<TVDBv4.ITVDBMetadataService>();
        }

        public bool HasV4ApiKey =>
           IsConfigured(Configuration["Services:TVDBServiceSettingsV4:ApiKey"]) &&
           IsConfigured(Configuration["Services:TVDBServiceSettingsV4:Pin"]);

        private static bool IsConfigured(string? value) => !string.IsNullOrWhiteSpace(value) && value != "USER-SECRET";
    }
}
