using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TMDB.v3.Model;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.MetadataService.TVDB.v4.Model;
using MediaScout.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MediaScout.TestServices;

/// <summary>Found and called by UiTestHooks in the real app: every metadata service becomes a no-network stand-in.</summary>
public sealed class Registration : IUiTestServices
{
    // TVDB artwork types the app reads (see TvdbMappingExtensions).
    private static readonly Dictionary<string, (int Series, int Season)> TvdbTypes = new()
    {
        ["Banner"] = (1, 6),
        ["Poster"] = (2, 7),
        ["Backdrop"] = (3, 8)
    };

    public void Register(IServiceCollection services)
    {
        string scriptPath = Path.Combine(UserDataLocations.TestRoot!, "fake-metadata.json");

        // The artwork dialogs list whatever the script offers; everything else answers with nothing.
        services.AddSingleton(_ => FakeService.Create<ITVDBMetadataService>((name, args) => name switch
        {
            nameof(ITVDBMetadataService.GetSeriesExtendedByIdAsync) => TvSeries(FakeMetadataScript.Load(scriptPath), (long)args[0]!),
            nameof(ITVDBMetadataService.GetSeasonExtendedByIdAsync) => TvSeason(FakeMetadataScript.Load(scriptPath), (long)args[0]!),
            _ => null
        }));
        services.AddSingleton(_ => FakeService.Create<ITMDBMetadataService>((name, args) => name switch
        {
            nameof(ITMDBMetadataService.GetMovieImagesAsync) => MovieImages(FakeMetadataScript.Load(scriptPath), (int)args[0]!),
            nameof(ITMDBMetadataService.SearchMovieAsync) => FindMovies(FakeMetadataScript.Load(scriptPath), (string)args[0]!),
            nameof(ITMDBMetadataService.SearchPersonAsync) => FindPeople(FakeMetadataScript.Load(scriptPath), (string)args[0]!),
            nameof(ITMDBMetadataService.GetPersonImagesAsync) => PersonPhotos(FakeMetadataScript.Load(scriptPath), (int)args[0]!),
            _ => null
        }));
        services.AddSingleton(_ => FakeService.Create<IOpenSubtitlesMetadataService>());

        services.AddSingleton<MetadataSearchService>();
        services.AddSingleton<IMetadataSearchService>(sp =>
            new ScriptedMetadataSearchService(sp.GetRequiredService<MetadataSearchService>(), scriptPath));
    }

    private static Artwork ToArtwork(FakeMetadataScript.ImageEntry image, int type, int id) =>
        new() { Id = id, Image = image.Url, Thumbnail = image.Url, Language = image.Language, Score = image.Score, Type = type, Width = 680, Height = 1000 };

    private static SeriesExtended? TvSeries(FakeMetadataScript script, long id)
    {
        if (!script.TvImages.TryGetValue(id.ToString(), out FakeMetadataScript.TvImageSet? set))
        {
            return null;
        }

        int next = 1;
        return new SeriesExtended
        {
            Id = id,
            Artworks = [.. set.Series.Select(i => ToArtwork(i, TvdbTypes[i.Kind].Series, next++))],
            Seasons = [.. set.Seasons.Keys.Select(n => new Season { Id = id * 1000 + int.Parse(n), SeriesId = id, Number = int.Parse(n) })]
        };
    }

    private static SeasonExtended? TvSeason(FakeMetadataScript script, long seasonId)
    {
        long seriesId = seasonId / 1000;
        string number = (seasonId % 1000).ToString();
        if (!script.TvImages.TryGetValue(seriesId.ToString(), out FakeMetadataScript.TvImageSet? set) || !set.Seasons.TryGetValue(number, out List<FakeMetadataScript.ImageEntry>? images))
        {
            return null;
        }

        int next = 1000;
        return new SeasonExtended
        {
            Id = seasonId,
            SeriesId = seriesId,
            Number = int.Parse(number),
            Artwork = [.. images.Select(i => ToArtwork(i, TvdbTypes[i.Kind].Season, next++))]
        };
    }

    // The Process All Movies dialog's search: every scripted movie whose title contains the query (so an unknown name finds nothing).
    private static Page<MovieSummary> FindMovies(FakeMetadataScript script, string query) =>
        new()
        {
            Results = [.. script.Movies.Where(m => m.Value.Title.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Select(m => new MovieSummary { Id = int.Parse(m.Key), Title = m.Value.Title, ReleaseDate = DateTime.TryParse(m.Value.ReleaseDate, out DateTime d) ? d : null })]
        };

    private static Page<Person> FindPeople(FakeMetadataScript script, string query) =>
        new()
        {
            Results = [.. script.People.Where(p => p.Key.Contains(query, StringComparison.OrdinalIgnoreCase)).Select(p => new Person { Id = p.Value.Id, Name = p.Key, ProfilePath = p.Value.Photos.FirstOrDefault() })]
        };

    private static PersonImages PersonPhotos(FakeMetadataScript script, int id) =>
        new()
        {
            Id = id,
            Profiles = [.. script.People.Values.Where(p => p.Id == id).SelectMany(p => p.Photos).Select(url => new PersonImage { FilePath = url, Width = 500, Height = 750 })]
        };

    private static MovieImages? MovieImages(FakeMetadataScript script, int id)
    {
        if (!script.MovieImages.TryGetValue(id.ToString(), out List<FakeMetadataScript.ImageEntry>? images))
        {
            return null;
        }

        static MovieImage ToImage(FakeMetadataScript.ImageEntry i) =>
            new() { FilePath = i.Url, Width = 680, Height = 1000, Iso639_1 = i.Language, VoteAverage = i.Score };

        return new MovieImages
        {
            Id = id,
            Posters = [.. images.Where(i => i.Kind == "Poster").Select(ToImage)],
            Backdrops = [.. images.Where(i => i.Kind == "Backdrop").Select(ToImage)]
        };
    }
}
