using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MediaScout.Helpers
{
    /// <summary>
    /// Finds the movie folders under a movies root that may group them in genre folders
    /// (<c>Root\Action\Heat (1995)</c>, as Kodi libraries often do) as well as the flat layout (<c>Root\Heat (1995)</c>).
    /// A folder is a movie if it carries MediaScout metadata or holds a video; a folder that holds no movie of its own but
    /// has movie folders beneath it is a container. Anything unrecognised stays a movie, as it always was.
    /// </summary>
    public static class MovieFolderClassifier
    {
        /// <summary>How many levels below the root a container may sit (the root's children are level 1).</summary>
        public const int MaxDepth = 4;

        // Sub-folders of a movie that are not movies themselves: subtitles, the extras folders Kodi, Plex, Jellyfin and Emby read,
        // Kodi's artwork folders, multi-disc parts, and the inside of a DVD or Blu-ray structure.
        private static readonly Regex NonMovieFolderName = new(
            @"^(subs?|subtitles?|extras?|featurettes?|behind the scenes|deleted scenes|interviews?|scenes?|shorts?|clips?|other|"
            + @"theme-music|backdrops|specials|trailers?|samples?|extrafanart|extrathumbs|\.actors|cd ?\d+|dis[ck] ?\d+|part ?\d+|"
            + @"video_ts|audio_ts|bdmv|certificate)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <param name="MovieFolders">Full paths of every movie folder found, in discovery order.</param>
        /// <param name="UnsortedContainers">Genre folders that also hold loose video files directly.</param>
        public sealed record Result(List<string> MovieFolders, List<string> UnsortedContainers);

        private enum Kind { Unrecognised, Movie, Container }

        public static Result Enumerate(string root, IEnumerable<string> allowedExtensions, Func<bool>? isCancelled = null)
        {
            HashSet<string> extensions = new(
                allowedExtensions.Select(e => e.Trim()).Where(e => e.Length > 0),
                StringComparer.OrdinalIgnoreCase);

            Result result = new([], []);
            foreach (DirectoryInfo child in SubDirectories(new DirectoryInfo(root), skipNonMovieNames: false))
            {
                if (isCancelled?.Invoke() == true) break;
                Collect(child, 1, extensions, result, isCancelled);
            }

            return result;
        }

        /// <summary>True when <paramref name="folder"/> holds nothing but movie folders (a genre grouping) rather than being a movie.</summary>
        public static bool IsContainer(string folder, IEnumerable<string> allowedExtensions, int depth = 1) =>
            Classify(new DirectoryInfo(folder), depth, ToSet(allowedExtensions)) == Kind.Container;

        private static HashSet<string> ToSet(IEnumerable<string> allowedExtensions) =>
            new(allowedExtensions.Select(e => e.Trim()).Where(e => e.Length > 0), StringComparer.OrdinalIgnoreCase);

        private static void Collect(DirectoryInfo dir, int depth, HashSet<string> extensions, Result result, Func<bool>? isCancelled)
        {
            if (Classify(dir, depth, extensions) != Kind.Container)
            {
                result.MovieFolders.Add(dir.FullName);
                return;
            }

            if (HasVideo(dir, extensions))
            {
                result.UnsortedContainers.Add(dir.FullName);
            }

            foreach (DirectoryInfo child in SubDirectories(dir))
            {
                if (isCancelled?.Invoke() == true) return;
                Collect(child, depth + 1, extensions, result, isCancelled);
            }
        }

        private static Kind Classify(DirectoryInfo dir, int depth, HashSet<string> extensions)
        {
            if (HasMarker(dir))
            {
                return Kind.Movie;
            }

            bool hasVideo = HasVideo(dir, extensions);
            if (depth >= MaxDepth)
            {
                return hasVideo ? Kind.Movie : Kind.Unrecognised;
            }

            List<DirectoryInfo> children = SubDirectories(dir);
            if (hasVideo)
            {
                // A video beside movie folders (not extras): a genre folder with a loose file in it.
                return children.Any(HasMarker) ? Kind.Container : Kind.Movie;
            }

            foreach (DirectoryInfo child in children)
            {
                if (Classify(child, depth + 1, extensions) != Kind.Unrecognised)
                {
                    return Kind.Container;
                }
            }

            return Kind.Unrecognised;
        }

        // A folder that is certainly a movie: it has MediaScout's metadata, or holds a DVD or Blu-ray (a VIDEO_TS or BDMV folder, a
        // VIDEO_TS.IFO file, or an ISO image), whatever the allowed video types are.
        private static bool HasMarker(DirectoryInfo dir) =>
            File.Exists(Path.Combine(dir.FullName, "movie.nfo")) || File.Exists(Path.Combine(dir.FullName, "mymovies.xml")) || HasDisc(dir);

        private static bool HasDisc(DirectoryInfo dir)
        {
            try
            {
                return Directory.Exists(Path.Combine(dir.FullName, "VIDEO_TS")) || Directory.Exists(Path.Combine(dir.FullName, "BDMV"))
                    || File.Exists(Path.Combine(dir.FullName, "VIDEO_TS.IFO"))
                    || dir.EnumerateFiles("*.iso").Any();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                return false;
            }
        }

        private static bool HasVideo(DirectoryInfo dir, HashSet<string> extensions)
        {
            try
            {
                return dir.EnumerateFiles().Any(f => extensions.Contains(f.Extension));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                return false;
            }
        }

        private static List<DirectoryInfo> SubDirectories(DirectoryInfo dir, bool skipNonMovieNames = true)
        {
            try
            {
                return dir.EnumerateDirectories()
                    .Where(d => !LibraryFolders.IsIgnored(d) && (!skipNonMovieNames || !NonMovieFolderName.IsMatch(d.Name)))
                    .ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                return [];
            }
        }
    }
}
