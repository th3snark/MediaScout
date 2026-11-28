using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MediaScout.Enums;

namespace MediaScout.Helpers
{
    // Shared by MovieScout and TVScout: computes where an external subtitle sidecar file belongs and
    // finds the ones a given video already has, following the naming convention research established
    // for this feature - "<video-base-name>.<lang>[.forced|.sdh].<ext>", matched by Kodi, Plex, and
    // Jellyfin/Emby alike (see the External Subtitle Download Support plan).
    public static class SubtitleSidecarHelper
    {
        public static SubtitleStorageLocation ParseStorageLocation(string? stored) =>
           Enum.TryParse(stored, out SubtitleStorageLocation parsed) ? parsed : SubtitleStorageLocation.NextToVideo;

        // Falls back to the video's own directory whenever CustomFolder is selected but no folder has
        // actually been configured yet, so a half-finished setting never silently loses subtitles into
        // a blank path.
        public static string ResolveSidecarDirectory(string videoDirectory, SubtitleStorageLocation location, string? customFolder)
        {
            if (IsUsingCustomFolder(location, customFolder))
            {
                return customFolder!;
            }

            return videoDirectory;
        }

        // True only when CustomFolder mode is selected AND a folder has actually been configured -
        // i.e. exactly when ResolveSidecarDirectory returns the custom folder rather than falling back
        // to the video's own directory. Checking SubtitleStorageLocation alone doesn't tell you whether
        // that fallback happened - callers use this to decide whether "shared flat folder" behavior
        // applies (the collision index, and skipping a sidecar move when the video's own folder
        // changes), so that behavior is never mistakenly applied to what is, in the fallback case, an
        // ordinary next-to-video sidecar (found once live: a subtitle downloaded before
        // CustomSubtitleFolder was filled in left a collision-index file sitting in a plain movie
        // folder, where the shared-folder concept doesn't apply at all).
        public static bool IsUsingCustomFolder(SubtitleStorageLocation location, string? customFolder) =>
           location == SubtitleStorageLocation.CustomFolder && !string.IsNullOrWhiteSpace(customFolder);

        public static string BuildFileName(string videoBaseName, string? languageCode, SubtitleVariant variant, string extension)
        {
            StringBuilder builder = new(videoBaseName);

            if (!string.IsNullOrEmpty(languageCode))
            {
                builder.Append('.').Append(languageCode);
            }

            switch (variant)
            {
                case SubtitleVariant.Forced:
                    builder.Append(".forced");
                    break;
                case SubtitleVariant.Sdh:
                    builder.Append(".sdh");
                    break;
            }

            builder.Append(extension);
            return builder.ToString();
        }

        // OpenSubtitles' per-file "file_name" is frequently just the uploader's release-name string
        // (e.g. "We.the.Millers.2013.BluRay.x264-SPARKS") with no real file extension at all - naively
        // trusting Path.GetExtension on it picks up the last dot-separated release-name segment (e.g.
        // ".x264-SPARKS") as if it were a genuine extension, producing a sidecar no player recognizes
        // and that AllowedSubtitles-based rename/move/enumeration logic can never find again (a real,
        // observed bug - see the External Subtitle Download Support plan). Only trust an extension
        // pulled from the source file name when it's one MediaScout actually recognizes as a subtitle
        // extension; otherwise fall back to defaultExtension.
        public static string ResolveDownloadExtension(string? sourceFileName, IEnumerable<string> allowedSubtitleExtensions, string defaultExtension = ".srt")
        {
            if (!string.IsNullOrEmpty(sourceFileName))
            {
                string candidate = Path.GetExtension(sourceFileName);
                foreach (string allowed in allowedSubtitleExtensions)
                {
                    if (string.Equals(candidate, allowed, StringComparison.OrdinalIgnoreCase))
                    {
                        return candidate;
                    }
                }
            }

            return defaultExtension;
        }

        // Finds every sidecar subtitle file that already belongs to a given video - both the legacy
        // flat form ("Movie.srt", the only shape MediaScout wrote/moved before external subtitle
        // downloads existed) and the language/flag-tagged form downloaded subtitles use
        // ("Movie.en.forced.srt") - so a rename/move never orphans either kind. A candidate matches
        // when its name (minus extension) equals the video's base name exactly, or starts with
        // "<base>." - never a bare prefix match, so a sanitized base name like "Movie" can't
        // accidentally sweep up an unrelated file such as "Movie 2.srt".
        public static IEnumerable<FileInfo> EnumerateExistingSidecars(string searchDirectory, string videoBaseName, IEnumerable<string> allowedSubtitleExtensions)
        {
            if (!Directory.Exists(searchDirectory))
            {
                yield break;
            }

            string taggedPrefix = videoBaseName + ".";

            foreach (string extension in allowedSubtitleExtensions)
            {
                foreach (string candidatePath in Directory.EnumerateFiles(searchDirectory, "*" + extension))
                {
                    string nameWithoutExtension = Path.GetFileNameWithoutExtension(candidatePath);

                    if (string.Equals(nameWithoutExtension, videoBaseName, StringComparison.OrdinalIgnoreCase) ||
                        nameWithoutExtension.StartsWith(taggedPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return new FileInfo(candidatePath);
                    }
                }
            }
        }

        // Computes the (source, new file name) pairs for a rename - each existing sidecar keeps
        // whatever tail it already has (".srt", ".en.forced.srt", ...), only the base name changes.
        public static IEnumerable<(FileInfo Source, string DestinationFileName)> ComputeRenamedSidecars(
           string sidecarDirectory, string oldVideoBaseName, string newVideoBaseName, IEnumerable<string> allowedSubtitleExtensions)
        {
            foreach (FileInfo sidecar in EnumerateExistingSidecars(sidecarDirectory, oldVideoBaseName, allowedSubtitleExtensions))
            {
                string tail = sidecar.Name.Substring(oldVideoBaseName.Length);
                yield return (sidecar, newVideoBaseName + tail);
            }
        }

        // Computes the (source, file name) pairs for a move into a new folder - the file name itself
        // is unchanged, only its directory moves. Deliberately returns the sidecar's own existing name
        // rather than rebuilding it from the video's name+extension, since the video file's own
        // extension is not part of a subtitle's file name.
        public static IEnumerable<(FileInfo Source, string DestinationFileName)> ComputeMovedSidecars(
           string sidecarDirectory, string videoBaseName, IEnumerable<string> allowedSubtitleExtensions)
        {
            foreach (FileInfo sidecar in EnumerateExistingSidecars(sidecarDirectory, videoBaseName, allowedSubtitleExtensions))
            {
                yield return (sidecar, sidecar.Name);
            }
        }

        // Extracts the (Language, Forced, Sdh) triple BuildFileName encoded into a tagged sidecar's
        // name - the inverse of BuildFileName, minus the extension. Returns null for the legacy
        // untagged "<base><ext>" shape, which carries no language information to show. Forced and Sdh
        // are mutually exclusive per BuildFileName's own naming convention (one variant per file).
        public static (string? Language, bool Forced, bool Sdh)? ParseSidecarLanguageTag(string fileName, string videoBaseName)
        {
            string nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
            if (string.Equals(nameWithoutExtension, videoBaseName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string tail = nameWithoutExtension.Substring(videoBaseName.Length + 1);
            string[] segments = tail.Split('.');
            string? language = segments.Length > 0 && segments[0].Length > 0 ? segments[0] : null;
            bool forced = Array.Exists(segments, s => string.Equals(s, "forced", StringComparison.OrdinalIgnoreCase));
            bool sdh = Array.Exists(segments, s => string.Equals(s, "sdh", StringComparison.OrdinalIgnoreCase));

            return (language, forced, sdh);
        }

        // Convenience wrapper for the External Subtitles chip (GUITypes/Movie.cs, GUITypes/Episode.cs):
        // resolves the sidecar directory for videoFilePath, enumerates its existing sidecars, and
        // parses each into the (Language, Forced, Sdh) shape StreamDetailsDisplayHelper knows how to
        // format - untagged (legacy/user-provided, no language known) sidecars are skipped, since
        // there's nothing meaningful to show for them on this chip.
        public static List<(string? Language, bool Forced, bool Sdh)> GetExternalSubtitleLanguageTags(
           string videoFilePath, IEnumerable<string> allowedSubtitleExtensions, SubtitleStorageLocation storageLocation, string? customSubtitleFolder)
        {
            string videoBaseName = Path.GetFileNameWithoutExtension(videoFilePath);
            string sidecarDirectory = ResolveSidecarDirectory(Path.GetDirectoryName(videoFilePath)!, storageLocation, customSubtitleFolder);

            List<(string? Language, bool Forced, bool Sdh)> tags = [];
            foreach (FileInfo sidecar in EnumerateExistingSidecars(sidecarDirectory, videoBaseName, allowedSubtitleExtensions))
            {
                var tag = ParseSidecarLanguageTag(sidecar.Name, videoBaseName);
                if (tag != null)
                {
                    tags.Add(tag.Value);
                }
            }

            return tags;
        }
    }
}
