using System;
using System.IO;
using MediaScout.Helpers;

namespace MediaScout.Scouts
{
    /// <summary>Writes a title's metadata file for a scout, saying on the transcript whether it was written or left alone.</summary>
    public static class ScoutMetadataWriter
    {
        /// <summary>
        /// Writes the file when it is missing, an update was asked for, the file belongs to a different match than the one just
        /// found, or the technical details changed underneath it; otherwise leaves it as it is. Returns whether the file on disk
        /// belonged to a different match.
        /// </summary>
        public static bool SaveIfNeeded<T>(
            string label, string filePath, string? matchId, Func<T, string?> idOf,
            bool forceUpdate, bool technicalDetailsChanged, Action save, Action<string, MediaScoutMessage.MessageType> log) where T : class
        {
            bool matchChanged = MetadataFileHelper.ExistingMatchDiffers<T>(filePath, matchId, idOf);
            log("Saving Metadata as " + label, MediaScoutMessage.MessageType.Task);
            if (forceUpdate || matchChanged || !File.Exists(filePath) || technicalDetailsChanged)
            {
                save();
                log("Done", MediaScoutMessage.MessageType.TaskResult);
            }
            else
            {
                log("Already Exists, skipping", MediaScoutMessage.MessageType.TaskResult);
            }

            return matchChanged;
        }
    }
}
