using System;
using System.IO;
using System.Text.Json;
using MediaScout.Models;

namespace MediaScout.Helpers
{
    // Reads/writes the per-title overrides sidecar and decides whether it applies to the current match.
    // The sidecar is a user-authored file beside the media, never part of tvshow.nfo/series.xml (those
    // are regenerated on re-match and their on-disk format must not change). Strip must leave it alone.
    public static class TitleOverridesStore
    {
        public const string FileName = "mediascout.overrides.json";

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public static string GetPath(string titleDirectory) => Path.Combine(titleDirectory, FileName);

        // Returns null when there is no sidecar, or it is unreadable/malformed (a bad file must never
        // break Process All - the global formats simply apply).
        public static TitleOverrides? Load(string titleDirectory)
        {
            try
            {
                string path = GetPath(titleDirectory);
                if (!File.Exists(path))
                {
                    return null;
                }

                return JsonSerializer.Deserialize<TitleOverrides>(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                return null;
            }
        }

        // An empty override set deletes the sidecar rather than leaving a no-op file behind.
        public static void Save(string titleDirectory, TitleOverrides overrides)
        {
            string path = GetPath(titleDirectory);
            if (overrides.IsEmpty)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                return;
            }

            AtomicFile.WriteAllText(path, JsonSerializer.Serialize(overrides, JsonOptions));
        }

        // Removes the sidecar, sending it to the Recycle Bin by default so a mistaken clear is recoverable
        // (as Strip does). Returns false when there was nothing to remove. Throws on an IO failure.
        public static bool Clear(string titleDirectory, bool recycle = true)
        {
            string path = GetPath(titleDirectory);
            if (!File.Exists(path))
            {
                return false;
            }

            if (recycle)
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            else
            {
                File.Delete(path);
            }

            return true;
        }

        public enum Status { None, Active, InactiveDifferentMatch }

        // Overrides apply only when the sidecar's MatchedId equals the currently matched ID. A sidecar
        // with no recorded ID never applies (the UI only writes one for an already-matched title).
        public static Status Evaluate(TitleOverrides? overrides, string? currentMatchedId)
        {
            if (overrides == null || overrides.IsEmpty)
            {
                return Status.None;
            }

            return !string.IsNullOrEmpty(overrides.MatchedId) && overrides.MatchedId == currentMatchedId
                ? Status.Active
                : Status.InactiveDifferentMatch;
        }

        public static string? Clean(string? format) => string.IsNullOrWhiteSpace(format) ? null : format;
    }
}
