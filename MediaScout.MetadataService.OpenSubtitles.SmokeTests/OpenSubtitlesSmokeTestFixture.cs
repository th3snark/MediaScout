using MediaScout.MetadataService.OpenSubtitles.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediaScout.MetadataService.OpenSubtitles.SmokeTests
{
    /// <summary>
    /// Bootstraps a real DI container against the live OpenSubtitles.com API, reading the API key
    /// from user secrets (see CLAUDE.md for the `dotnet user-secrets set` command).
    /// </summary>
    public sealed class OpenSubtitlesSmokeTestFixture
    {
        public IConfiguration Configuration { get; }
        public IOpenSubtitlesMetadataService Service { get; }

        public OpenSubtitlesSmokeTestFixture()
        {
            Configuration = new ConfigurationBuilder()
               .AddUserSecrets(assembly: typeof(OpenSubtitlesSmokeTestFixture).Assembly)
               .Build();

            var services = new ServiceCollection();

            services.AddLogging(configure => configure.AddConsole());
            services.AddSingleton(Configuration);

            services.AddOpenSubtitlesMetadataService(options =>
            {
                options.ApiKey = Configuration["Services:OpenSubtitlesServiceSettings:ApiKey"] ?? "unconfigured";
                options.UserAgent = "MediaScout.MetadataService.OpenSubtitles.SmokeTests v1";
            });

            var provider = services.BuildServiceProvider();

            Service = provider.GetRequiredService<IOpenSubtitlesMetadataService>();
        }

        public bool HasApiKey => IsConfigured(Configuration["Services:OpenSubtitlesServiceSettings:ApiKey"]);

        private static bool IsConfigured(string? value) => !string.IsNullOrWhiteSpace(value) && value != "USER-SECRET";
    }
}
