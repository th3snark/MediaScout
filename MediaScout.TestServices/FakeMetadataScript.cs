using System.Text.Json;

namespace MediaScout.TestServices;

/// <summary>
/// What the fake metadata returns, read from fake-metadata.json in the scratch data root on every call so a test can rewrite
/// it between operations. TV shows and movies are keyed by the matched ID.
/// </summary>
public sealed class FakeMetadataScript
{
    public int DelayMs { get; set; }

    public Dictionary<string, TvEntry> Tv { get; set; } = [];

    public Dictionary<string, MovieEntry> Movies { get; set; } = [];

    /// <summary>
    /// For the "Unsorted Files" / "Unsorted Episodes" buckets, where the real app searches by file name and lets the user pick:
    /// a file whose name contains a key here is matched to that ID (case-insensitive); any other file is skipped.
    /// </summary>
    public Dictionary<string, string> FileMatches { get; set; } = [];

    /// <summary>The artwork TVDB offers for a series, by matched series ID (the "Change Poster / Backdrop / Banner" dialogs list these).</summary>
    public Dictionary<string, TvImageSet> TvImages { get; set; } = [];

    /// <summary>The artwork TMDB offers for a movie, by matched movie ID.</summary>
    public Dictionary<string, List<ImageEntry>> MovieImages { get; set; } = [];

    /// <summary>People TMDB knows, by name: a cast member's name is searched, then their photos are listed by ID.</summary>
    public Dictionary<string, PersonEntry> People { get; set; } = [];

    public sealed class PersonEntry
    {
        public int Id { get; set; }

        /// <summary>Photo URLs, best first.</summary>
        public List<string> Photos { get; set; } = [];
    }

    public sealed class TvImageSet
    {
        public List<ImageEntry> Series { get; set; } = [];

        /// <summary>Artwork of one season, by season number.</summary>
        public Dictionary<string, List<ImageEntry>> Seasons { get; set; } = [];
    }

    /// <summary>Kind is Poster, Backdrop or Banner; Url is where the app downloads it from (the test serves it on localhost).</summary>
    public sealed class ImageEntry
    {
        public string Kind { get; set; } = "Poster";

        public string Url { get; set; } = string.Empty;

        public string Language { get; set; } = "eng";

        public int Score { get; set; }
    }

    public sealed class TvEntry
    {
        public string SeriesName { get; set; } = string.Empty;

        public string FirstAired { get; set; } = string.Empty;

        /// <summary>The other names the show goes by, which the title chooser offers when "Auto Select TV Show Title" is off.</summary>
        public List<string> AlternativeTitles { get; set; } = [];

        public List<EpisodeEntry> Episodes { get; set; } = [];
    }

    public sealed class EpisodeEntry
    {
        public int Season { get; set; }

        public int Episode { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Aired { get; set; } = string.Empty;
    }

    public sealed class MovieEntry
    {
        public string Title { get; set; } = string.Empty;

        public string Year { get; set; } = string.Empty;

        public string ReleaseDate { get; set; } = string.Empty;
    }

    public static FakeMetadataScript Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<FakeMetadataScript>(File.ReadAllText(path)) ?? new() : new();
}
