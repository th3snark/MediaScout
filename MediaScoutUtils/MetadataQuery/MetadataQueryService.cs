using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.DependencyInjection;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScoutUtils.MetadataQuery
{
    internal readonly record struct MovieSearchMatch(string Title, string Year, int TmdbId);

    internal readonly record struct TVShowSearchMatch(string Name, string Year, string TvdbId);

    // Bootstraps ITMDBMetadataService/ITVDBMetadataService the same lightweight way
    // MediaScout.MetadataService.TVDB.SmokeTests/TVDBSmokeTestFixture.cs does (a bare ServiceCollection,
    // not a full generic Host - this tool has no hosted services), reading API keys from MediaScoutUtils'
    // own dedicated UserSecretsId. Deliberately does not go through MediaScout/Services/MetadataSearchService.cs
    // (the equivalent search/fetch class inside the main app): that class's constructor also requires
    // IDialogService/IMessenger (WPF/MVVM-only abstractions) and its language handling reads
    // MediaScout.Properties.Settings.Default, which - per MediaScoutUtils.csproj's existing comment - is
    // keyed by the executing assembly's identity and would not reflect the real MediaScout.exe user's
    // settings from inside MediaScoutUtils.exe. Search language is hardcoded to "en" instead.
    internal sealed class MetadataQueryService
    {
        private const string NotConfiguredValue = "USER-SECRET";

        private readonly IConfiguration _configuration;
        private readonly IServiceProvider _provider;

        public MetadataQueryService()
        {
            _configuration = new ConfigurationBuilder()
               .AddUserSecrets(assembly: typeof(MetadataQueryService).Assembly)
               .Build();

            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton(_configuration);

            // TMDB v3's Bearer auth is read directly from IConfiguration at
            // "Services:TMDBServiceSettingsV3:AuthToken" - see IServiceCollectionExtensions.cs in
            // MediaScout.MetadataService.TMDB.
            services.AddTMDBMetadataService();

            services.AddTVDBMetadataServiceV4(options =>
            {
                options.ApiKey = _configuration["Services:TVDBServiceSettingsV4:ApiKey"];
                options.Pin = _configuration["Services:TVDBServiceSettingsV4:Pin"];
            });

            // Building the container itself is cheap and never throws - it's resolving
            // ITVDBMetadataService that eagerly validates ApiKey/Pin (via its PostConfigureOptions)
            // and throws if they're missing. So both services are resolved lazily, per-call, only
            // after IsTmdbConfigured/IsTvdbConfigured has already passed below -
            // otherwise a brand new, unconfigured MediaScoutUtils install would crash on first launch
            // (MainForm builds one MetadataQueryService as soon as the form is constructed).
            _provider = services.BuildServiceProvider();
        }

        public bool IsTmdbConfigured =>
            IsConfigured(_configuration["Services:TMDBServiceSettingsV3:AuthToken"]);

        public bool IsTvdbConfigured =>
            IsConfigured(_configuration["Services:TVDBServiceSettingsV4:ApiKey"]) &&
            IsConfigured(_configuration["Services:TVDBServiceSettingsV4:Pin"]);

        public async Task<IReadOnlyList<MovieSearchMatch>> SearchMoviesAsync(string title, int? year)
        {
            if (!IsTmdbConfigured)
            {
                throw new InvalidOperationException(
                    "TMDB is not configured for MediaScoutUtils. Run:\n" +
                    "dotnet user-secrets set \"Services:TMDBServiceSettingsV3:AuthToken\" \"<token>\" --project MediaScoutUtils");
            }

            var tmdbService = _provider.GetRequiredService<ITMDBMetadataService>();
            var page = await tmdbService.SearchMovieAsync(title, year, "en");

            return page.Results
               .Select(movie => new MovieSearchMatch(movie.Title!, movie.ReleaseDate?.Year.ToString() ?? "----", movie.Id))
               .ToList();
        }

        public async Task<IReadOnlyList<TVShowSearchMatch>> SearchTVShowsAsync(string name)
        {
            if (!IsTvdbConfigured)
            {
                throw new InvalidOperationException(
                    "TVDB is not configured for MediaScoutUtils. Run:\n" +
                    "dotnet user-secrets set \"Services:TVDBServiceSettingsV4:ApiKey\" \"<key>\" --project MediaScoutUtils\n" +
                    "dotnet user-secrets set \"Services:TVDBServiceSettingsV4:Pin\" \"<pin>\" --project MediaScoutUtils");
            }

            var tvdbService = _provider.GetRequiredService<ITVDBMetadataService>();
            var results = await tvdbService.SearchAsync(name, "series");

            return results
               .Select(result => new TVShowSearchMatch(result.Name!, result.Year ?? "----", result.TvdbId!))
               .ToList();
        }

        // Groups the show's flat episode list by SeasonNumber to get each season's exact episode
        // numbers in one call - the same grouping MediaScout/MetadataMapping/TvdbMappingExtensions.cs'
        // ToSeasons does internally, reduced here to number lists rather than full episode objects.
        // Deliberately returns actual episode numbers (not just a count): TVDB numbering isn't always
        // consecutive within a season - e.g. Breaking Bad's Specials season skips 6-19 - so a stub built
        // from a count alone would fabricate episodes TVDB never listed. Season 0 maps to "Specials",
        // matching TVShowStubGenerator's existing isSpecials convention.
        public async Task<IReadOnlyList<(string SeasonLabel, IReadOnlyList<int> EpisodeNumbers)>> GetSeasonEpisodesAsync(string tvdbId)
        {
            var tvdbService = _provider.GetRequiredService<ITVDBMetadataService>();
            var seriesEpisodes = await tvdbService.GetSeriesEpisodesByIdAsync(tvdbId);

            return seriesEpisodes.Episodes!
               .GroupBy(episode => episode.SeasonNumber)
               .OrderBy(group => group.Key)
               .Select(group => (
                   group.Key == 0 ? "Specials" : group.Key.ToString(),
                   (IReadOnlyList<int>)group.Select(episode => episode.Number).Distinct().OrderBy(number => number).ToList()))
               .ToList();
        }

        private static bool IsConfigured(string? value) =>
            !string.IsNullOrWhiteSpace(value) && value != NotConfiguredValue;
    }
}
