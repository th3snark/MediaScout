using System;
using System.Collections.Generic;
using System.IO;

namespace MediaScout.Helpers
{
    /// <summary>
    /// The rules behind the folder monitors (the TV and Movie drop boxes), kept apart from the file watchers and the window
    /// that hosts them.
    /// </summary>
    public sealed class DropBox
    {
        // A new file in a drop box raises several events (created, then changed as it is written), each queued as its own run. The
        // paths being processed are tracked (on the UI thread only) so a second event for the same file is ignored, and a file that
        // has already moved away is never picked up again.
        private readonly HashSet<string> _inProgress = [with(StringComparer.OrdinalIgnoreCase)];

        /// <summary>Takes the path for processing; false when it has gone, or another event is already processing it.</summary>
        public bool TryClaim(string path) => (File.Exists(path) || Directory.Exists(path)) && _inProgress.Add(path);

        public void Release(string path, bool claimed)
        {
            if (claimed)
            {
                _inProgress.Remove(path);
            }
        }

        /// <summary>
        /// Whether the file is still in use (being copied in, say): it is opened exclusively, and never created if it was just
        /// moved away.
        /// </summary>
        public static bool FileInUse(string filePath)
        {
            try
            {
                using (FileStream fileStream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    // Opening it is the whole test.
                }
                return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        /// <summary>
        /// Where a file dropped into the TV drop box belongs: when its folder is a Season or Specials folder the show is the
        /// parent, and the season number is read from the folder name (0 for Specials, -1 when it has none). The show name is
        /// null when the file sits directly in the drop box itself, because then there is no show folder to name it.
        /// </summary>
        public static (DirectoryInfo SeriesDirectory, string? ShowName, int SeasonNumber) ResolveTVPlacement(
            FileInfo file, string seasonFolderName, string specialsFolderName, string dropBoxLocation)
        {
            int seasonNumber = -1;
            DirectoryInfo seriesDirectoryInfo = file.Directory!;

            // Check if it is a Season Folder or Specials Folder. If the folder contains "Season" (or SeasonFolderName), infer it.
            if (seriesDirectoryInfo.Name.Contains(seasonFolderName) || seriesDirectoryInfo.Name.Contains(specialsFolderName))
            {
                seasonNumber = seriesDirectoryInfo.Name == specialsFolderName
                    ? 0
                    : FileSystemHelper.TryGetSeasonNumber(seriesDirectoryInfo.Name, seasonFolderName) ?? -1;

                seriesDirectoryInfo = seriesDirectoryInfo.Parent!;
            }

            string? showName = seriesDirectoryInfo.FullName != dropBoxLocation ? seriesDirectoryInfo.Name : null;
            return (seriesDirectoryInfo, showName, seasonNumber);
        }
    }
}
