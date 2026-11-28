using MediaScout.MetadataService.OpenSubtitles.Model;
using System.Threading.Tasks;
using Xunit;

namespace MediaScout.MetadataService.OpenSubtitles.SmokeTests
{
    /// <summary>
    /// Live-API coverage for the OpenSubtitles.com REST API. Skips (rather than fails) when
    /// Services:OpenSubtitlesServiceSettings:ApiKey isn't configured via `dotnet user-secrets set`
    /// against this project.
    /// </summary>
    public class OpenSubtitlesSmokeTests : IClassFixture<OpenSubtitlesSmokeTestFixture>
    {
        private readonly OpenSubtitlesSmokeTestFixture _fixture;

        public OpenSubtitlesSmokeTests(OpenSubtitlesSmokeTestFixture fixture)
        {
            _fixture = fixture;
        }

        private void SkipIfNotConfigured()
        {
            if (!_fixture.HasApiKey)
            {
                Assert.Skip("Services:OpenSubtitlesServiceSettings:ApiKey is not configured in user secrets.");
            }
        }

        [Fact]
        public async Task SearchSubtitlesAsync_FindsSubtitlesForTheMatrix()
        {
            SkipIfNotConfigured();

            var response = await _fixture.Service.SearchSubtitlesAsync(new SubtitleSearchQuery
            {
                ImdbId = "0133093",
                Languages = "en",
                Type = "movie",
            }, cancellationToken: TestContext.Current.CancellationToken);

            Assert.NotEmpty(response.Data!);
        }
    }
}
