using System;
using System.Collections.Generic;
using MediaScout.MetadataService.TVDB.v4.Model;

namespace MediaScout.MetadataService.TVDB.v4.Extensions
{
    /// <summary>
    /// TVDB v4's Artwork.Image entries (series/season extended endpoints) already come back as
    /// fully-qualified URLs, but Episode.Image (the plain /episodes endpoints) comes back as a
    /// host-relative path (e.g. "/banners/episodes/71326/42357.jpg") - handing that straight to an
    /// HttpClient with no BaseAddress throws "An invalid request URI was provided.".
    /// </summary>
    internal static class ImagePathExtensions
    {
        private const string ArtworksHost = "https://artworks.thetvdb.com";

        internal static string? CompleteImagePath(string? path)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("://"))
            {
                return path;
            }

            return ArtworksHost + (path.StartsWith("/", StringComparison.Ordinal) ? path : "/" + path);
        }

        internal static Episode? CompleteImagePath(this Episode? episode)
        {
            if (episode != null)
            {
                episode.Image = CompleteImagePath(episode.Image);
            }

            return episode;
        }

        internal static IEnumerable<Episode>? CompleteImagePaths(this IEnumerable<Episode>? episodes)
        {
            if (episodes != null)
            {
                foreach (var episode in episodes)
                {
                    episode.CompleteImagePath();
                }
            }

            return episodes;
        }

        internal static SeriesEpisodes? CompleteImagePaths(this SeriesEpisodes? seriesEpisodes)
        {
            seriesEpisodes?.Episodes.CompleteImagePaths();
            return seriesEpisodes;
        }
    }
}
