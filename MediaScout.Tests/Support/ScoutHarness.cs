using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Messaging;
using System.Net.Http;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Models;
using MediaScout.Models.XML;
using MediaScout.Scouts;

namespace MediaScout.Tests.Support;

/// <summary>
/// Runs the real TVScout / MovieScout against a scratch library in a temp folder, with explicit options (so nothing
/// reads or writes the user's settings) and fake metadata services (so nothing touches the network). Downloads,
/// subtitles and technical probing are off; what is exercised is the real rename, folder and metadata logic - the
/// closest an automated test gets to "Process All" on a small library. The log lines each scout writes are captured.
/// </summary>
internal sealed class ScoutHarness : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "MediaScoutScoutHarness_" + Guid.NewGuid().ToString("N"));

    public List<(string Text, MediaScoutMessage.MessageType Type)> Log { get; } = [];

    public ScoutHarness() => Directory.CreateDirectory(Root);

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }

    public string Folder(params string[] parts)
    {
        string path = Path.Combine([Root, .. parts]);
        Directory.CreateDirectory(path);
        return path;
    }

    public string File(string relativePath, string content = "")
    {
        string path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Folder names (not paths) directly under <paramref name="relativeFolder"/>, sorted.</summary>
    public string[] Directories(string relativeFolder = "") =>
        [.. Directory.GetDirectories(Path.Combine(Root, relativeFolder)).Select(d => Path.GetFileName(d)!).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)];

    /// <summary>File names directly under <paramref name="relativeFolder"/>, sorted.</summary>
    public string[] Files(string relativeFolder = "") =>
        [.. Directory.GetFiles(Path.Combine(Root, relativeFolder)).Select(f => Path.GetFileName(f)!).OrderBy(n => n, StringComparer.OrdinalIgnoreCase)];

    /// <summary>Every file and folder under the library, relative to it, sorted - handy to assert a whole result at once.</summary>
    public string[] Tree() =>
        [.. Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(p => Path.GetRelativePath(Root, p))
            .Where(p => !p.StartsWith("_imagesbyname", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)];

    public IEnumerable<string> LogText => Log.Select(l => l.Text);

    private void Record(string text, MediaScoutMessage.MessageType type, TranscriptContext? context) => Log.Add((text, type));

    // Options that mirror the app's defaults for naming, with every network/probe/download feature switched off.
    public static TVScoutOptions TvOptions(Action<TVScoutOptions>? change = null)
    {
        TVScoutOptions options = new()
        {
            RenameFiles = true,
            MoveTVFiles = true,
            SeasonFolderName = "Season|Seasons",
            SpecialsFolderName = "Special|Specials",
            SeasonNameFormat = "Season {1}",
            SpecialNameFormat = "Specials",
            TVFileNameFormat = "{0} - {1}x{3} - {2}",
            TVFolderNameFormat = "{0}",
            SeasonNumZeroPadding = 2,
            SeasonFolderNumZeroPadding = 2,
            EpisodeNumZeroPadding = 2,
            AllowedFileTypes = [".mkv", ".mp4", ".avi"],
            AllowedSubtitles = [".srt"],
            SubtitleLanguages = [],
            SaveXBMCMeta = true,
            FileNameReplaceChar = "-",
            Language = "en"
        };
        change?.Invoke(options);
        return options;
    }

    public static MovieScoutOptions MovieOptions(Action<MovieScoutOptions>? change = null)
    {
        MovieScoutOptions options = new()
        {
            RenameMovieFiles = true,
            MoveMovieFiles = true,
            MovieFileNameFormat = "{0}",
            MovieFolderNameFormat = "{0} ({1})",
            AllowedFileTypes = [".mkv", ".mp4", ".avi"],
            AllowedSubtitles = [".srt"],
            SubtitleLanguages = [],
            SaveXBMCMeta = true,
            FileNameReplaceChar = "-"
        };
        change?.Invoke(options);
        return options;
    }

    public TVScout CreateTvScout(TVScoutOptions options, TVShowXML show)
    {
        IOpenSubtitlesMetadataService subtitles = FakeService.Create<IOpenSubtitlesMetadataService>();
        WeakReferenceMessenger messenger = new();
        TVScout scout = new(options, Record, Path.Combine(Root, "_imagesbyname"), FakeService.Create<ITVDBMetadataService>(), FakeService.Create<ITMDBMetadataService>(), subtitles, new ImageDownloadHelper(new HttpClient(), messenger), new SubtitleDownloadHelper(subtitles, messenger))
        {
            TVShowXML = show
        };
        return scout;
    }

    public MovieScout CreateMovieScout(MovieScoutOptions options, MovieXML movie)
    {
        IOpenSubtitlesMetadataService subtitles = FakeService.Create<IOpenSubtitlesMetadataService>();
        WeakReferenceMessenger messenger = new();
        MovieScout scout = new(options, Record, Path.Combine(Root, "_imagesbyname"), FakeService.Create<ITMDBMetadataService>(), subtitles, new ImageDownloadHelper(new HttpClient(), messenger), new SubtitleDownloadHelper(subtitles, messenger))
        {
            MovieXML = movie
        };
        return scout;
    }

    /// <summary>A fetched TV show as the metadata layer would return it: episodes per season, each with an air date.</summary>
    public static TVShowXML Show(string id, string name, string firstAired, params (int Season, int Episode, string Title, string Aired)[] episodes)
    {
        TVShowXML show = new() { ID = id, SeriesName = name, FirstAired = firstAired, Year = firstAired.Length >= 4 ? firstAired[..4] : null };
        foreach (var episode in episodes)
        {
            if (!show.Seasons.TryGetValue(episode.Season, out SeasonXML? season))
            {
                season = new SeasonXML(episode.Season, id);
                show.Seasons[episode.Season] = season;
            }

            season.Episodes[episode.Episode] = new EpisodeXML
            {
                ID = $"{id}{episode.Season:00}{episode.Episode:00}",
                EpisodeName = episode.Title,
                EpisodeNumber = episode.Episode.ToString(),
                SeasonNumber = episode.Season.ToString(),
                FirstAired = episode.Aired
            };
        }

        return show;
    }
}
