using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MediaScout.Helpers
{
    // In "Custom subtitle folder" mode (SubtitleStorageLocation.CustomFolder) every title in the
    // library shares ONE flat folder, matched purely by file name - unlike sidecar-next-to-video mode,
    // where a name collision between two different titles is structurally impossible. This index
    // remembers which video last wrote each subtitle file name in that shared folder, so a later write
    // for a DIFFERENT video that would produce the same file name can be detected and refused instead
    // of silently overwriting a different title's subtitle (the same "never lose/overwrite media"
    // stance already applied to video renames elsewhere in this app).
    public static class CustomSubtitleFolderIndex
    {
        private const string IndexFileName = "mediascout-subtitle-index.json";

        // Reserves targetFileName for ownerVideoFullPath. Returns true (and records the reservation)
        // when the name is free or already owned by this same video; returns false without changing
        // anything when it's already owned by a different video, so the caller can refuse/warn instead
        // of overwriting.
        public static bool TryReserve(string customFolder, string targetFileName, string ownerVideoFullPath, out bool ownedByAnotherVideo)
        {
            string indexPath = Path.Combine(customFolder, IndexFileName);
            Dictionary<string, string> index = Load(indexPath);

            if (index.TryGetValue(targetFileName, out string? existingOwner) &&
                !string.Equals(existingOwner, ownerVideoFullPath, StringComparison.OrdinalIgnoreCase))
            {
                ownedByAnotherVideo = true;
                return false;
            }

            ownedByAnotherVideo = false;
            index[targetFileName] = ownerVideoFullPath;
            Save(indexPath, index);
            return true;
        }

        // Releases fileName's reservation when it's still owned by ownerVideoFullPath, so a deleted
        // sidecar doesn't leave a dangling entry that could wrongly refuse a future, unrelated video's
        // legitimate use of that same file name. A no-op (not an error) when the entry is already gone
        // or owned by a different video - deleting one video's own sidecar should never touch another
        // video's reservation.
        public static void Release(string customFolder, string fileName, string ownerVideoFullPath)
        {
            string indexPath = Path.Combine(customFolder, IndexFileName);
            Dictionary<string, string> index = Load(indexPath);

            if (index.TryGetValue(fileName, out string? existingOwner) &&
                string.Equals(existingOwner, ownerVideoFullPath, StringComparison.OrdinalIgnoreCase))
            {
                index.Remove(fileName);
                Save(indexPath, index);
            }
        }

        private static Dictionary<string, string> Load(string indexPath)
        {
            if (File.Exists(indexPath))
            {
                try
                {
                    string json = File.ReadAllText(indexPath);
                    Dictionary<string, string>? deserialized = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    if (deserialized != null)
                    {
                        return new Dictionary<string, string>(deserialized, StringComparer.OrdinalIgnoreCase);
                    }
                }
                catch (Exception ex) when (ex is IOException or JsonException)
                {
                    // A corrupt/unreadable index must never block subtitle downloads - worst case is
                    // one missed collision check against a stale/reset index, not a crash.
                }
            }

            return [with(StringComparer.OrdinalIgnoreCase)];
        }

        private static void Save(string indexPath, Dictionary<string, string> index)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
                AtomicFile.WriteAllText(indexPath, JsonSerializer.Serialize(index));
            }
            catch (IOException)
            {
                // Best-effort - a failed save just means the next write re-checks a slightly stale index.
            }
        }
    }
}
