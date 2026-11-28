using System;
using System.Collections.Generic;
using System.IO;

namespace MediaScout.Helpers
{
    /// <summary>Folders in a library that are never a movie, show or genre: the system's and the NAS's own housekeeping folders.</summary>
    public static class LibraryFolders
    {
        // Synology, QNAP and Windows housekeeping, which a NAS puts beside (and inside) every folder.
        private static readonly HashSet<string> SystemNames =
        [
            with(StringComparer.OrdinalIgnoreCase),
            "@eaDir", "#recycle", "#snapshot", "@Recycle", "@Recently-Snapshot", ".@__thumb", "$RECYCLE.BIN", "System Volume Information", "lost+found",
        ];

        /// <summary>
        /// True for a folder to leave out of a library listing: a hidden or system folder, a dot-folder (".actors", ".grab"), or a
        /// known NAS or Windows housekeeping folder.
        /// </summary>
        public static bool IsIgnored(DirectoryInfo folder)
        {
            if (folder.Name.StartsWith('.') || SystemNames.Contains(folder.Name))
            {
                return true;
            }

            try
            {
                return (folder.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}
