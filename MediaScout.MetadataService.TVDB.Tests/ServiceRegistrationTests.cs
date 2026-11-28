using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MediaScout.MetadataService.TVDB.Tests
{
    public class ServiceRegistrationTests
    {
        [Fact]
        public void AddTVDBMetadataServiceV4_ResolvesTheServiceWithItsHandlerPipeline()
        {
            ServiceCollection services = new();
            services.AddLogging();
            services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
            services.AddTVDBMetadataServiceV4(options =>
            {
                options.ApiKey = "key";
                options.Pin = "pin";
                options.CacheEnabled = false;
            });

            using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

            Assert.NotNull(provider.GetRequiredService<ITVDBMetadataService>());
        }
    }
}
