using MediaScout.GUITypes;
using MediaScout.Models.XML;
using MediaScout.Services;

namespace MediaScout.TestServices;

/// <summary>
/// The app's metadata search with the network part scripted. A title that already carries an ID on disk keeps it (the real
/// service's behaviour, which never searches then); a title without one is skipped instead of opening a search dialog; the
/// series / movie details come from fake-metadata.json instead of TVDB / TMDB.
/// </summary>
public sealed class ScriptedMetadataSearchService : IMetadataSearchService
{
    private readonly MetadataSearchService _real;
    private readonly string _scriptPath;

    public ScriptedMetadataSearchService(MetadataSearchService real, string scriptPath)
    {
        _real = real;
        _scriptPath = scriptPath;
    }

    public Task<SearchResultsDecision> SearchForIdAsync(object item, bool isMovie, string searchObjectName, string? searchTerm, bool canUserSkip, bool forceEnterSearchTerm, CancellationToken cancellationToken = default)
    {
        if (item is Movie { IsUnsortedFileCollection: true } or TVShow { IsUnsortedEpisodeCollection: true })
        {
            return Task.FromResult(MatchByFileName(searchObjectName, searchTerm));
        }

        string? id = null;
        if (item is TVShow show)
        {
            show.Load();
            id = show.ID;
        }
        else if (item is Movie movie)
        {
            movie.Load();
            id = movie.ID;
        }

        // A title with no ID on disk (a file the folder monitor picked up from its drop box) is matched by name like the unsorted buckets.
        return string.IsNullOrEmpty(id)
            ? Task.FromResult(MatchByFileName(searchObjectName, searchTerm))
            : _real.SearchForIdAsync(item, isMovie, searchObjectName, searchTerm, canUserSkip, false, cancellationToken);
    }

    private SearchResultsDecision MatchByFileName(string searchObjectName, string? searchTerm)
    {
        FakeMetadataScript script = FakeMetadataScript.Load(_scriptPath);
        string text = $"{searchObjectName} {searchTerm}";
        KeyValuePair<string, string> match = script.FileMatches.FirstOrDefault(m => text.Contains(m.Key, StringComparison.OrdinalIgnoreCase));
        return match.Key is null
            ? new SearchResultsDecision { Decision = DecisionType.Skip }
            : new SearchResultsDecision { Decision = DecisionType.Continue, SelectedID = match.Value, SelectedName = match.Key };
    }

    public async Task<TVShowXML> GetTvShowXmlAsync(string seriesId, string? searchTerm = null, CancellationToken cancellationToken = default)
    {
        FakeMetadataScript script = FakeMetadataScript.Load(_scriptPath);
        await Task.Delay(script.DelayMs, cancellationToken);
        if (!script.Tv.TryGetValue(seriesId, out FakeMetadataScript.TvEntry? entry))
        {
            throw new InvalidOperationException($"No scripted TV show with ID {seriesId}");
        }

        TVShowXML show = new()
        {
            ID = seriesId,
            SeriesName = entry.SeriesName,
            FirstAired = entry.FirstAired,
            Year = entry.FirstAired.Length >= 4 ? entry.FirstAired[..4] : null,
            AlternativeTitles = [.. entry.AlternativeTitles]
        };
        foreach (FakeMetadataScript.EpisodeEntry episode in entry.Episodes)
        {
            if (!show.Seasons.TryGetValue(episode.Season, out SeasonXML? season))
            {
                season = new SeasonXML(episode.Season, seriesId);
                show.Seasons[episode.Season] = season;
            }

            season.Episodes[episode.Episode] = new EpisodeXML
            {
                ID = $"{seriesId}{episode.Season:00}{episode.Episode:00}",
                EpisodeName = episode.Title,
                EpisodeNumber = episode.Episode.ToString(),
                SeasonNumber = episode.Season.ToString(),
                FirstAired = episode.Aired
            };
        }

        return show;
    }

    public async Task<MovieXML> GetMovieXmlAsync(string movieId, CancellationToken cancellationToken = default)
    {
        FakeMetadataScript script = FakeMetadataScript.Load(_scriptPath);
        await Task.Delay(script.DelayMs, cancellationToken);
        if (!script.Movies.TryGetValue(movieId, out FakeMetadataScript.MovieEntry? entry))
        {
            throw new InvalidOperationException($"No scripted movie with ID {movieId}");
        }

        return new MovieXML { ID = movieId, Title = entry.Title, Year = entry.Year, ReleaseDate = entry.ReleaseDate };
    }

    public Task<EpisodeXML?> GetEpisodeXmlAsync(string seriesId, int seasonNumber, int episodeNumber, CancellationToken cancellationToken = default) => Task.FromResult<EpisodeXML?>(null);
}
