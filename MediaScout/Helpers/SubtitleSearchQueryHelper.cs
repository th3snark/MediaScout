using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.Models.XML;

namespace MediaScout.Helpers
{
    // Builds the SubtitleSearchQuery for a movie/episode identically for both the automatic
    // (MovieScout/TVScout) and manual ("Change Subtitle...") search paths, so the two can never drift
    // apart on how identity fields are mapped.
    public static class SubtitleSearchQueryHelper
    {
        public static SubtitleSearchQuery BuildForMovie(MovieXML movieXml, string? movieHash, string[] languages) =>
           new()
           {
               ImdbId = movieXml.IMDBID,
               TmdbId = movieXml.ID,
               Type = "movie",
               Languages = string.Join(",", languages),
               MovieHash = movieHash,
           };

        public static SubtitleSearchQuery BuildForEpisode(TVShowXML showXml, int seasonNumber, int episodeNumber, string? movieHash, string[] languages) =>
           new()
           {
               ParentImdbId = showXml.IMDBID,
               SeasonNumber = seasonNumber,
               EpisodeNumber = episodeNumber,
               Type = "episode",
               Languages = string.Join(",", languages),
               MovieHash = movieHash,
           };
    }
}
