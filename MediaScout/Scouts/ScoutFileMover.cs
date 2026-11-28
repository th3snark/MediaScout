using System;
using System.IO;
using MediaScout.Helpers;

namespace MediaScout.Scouts
{
    /// <summary>
    /// Moves or renames one file for a scout, saying what it is doing on the transcript. Never replaces a different file that
    /// is already at the destination and never asks: the incoming file takes the next free numbered name instead, so a batch
    /// is never held up and no media is lost.
    /// </summary>
    public static class ScoutFileMover
    {
        /// <summary>Returns the file as it is afterwards: at the destination when the move worked, otherwise still the source.</summary>
        public static FileInfo Move(string source, string destination, bool isRenameOperation, bool overwrite, Action<string, MediaScoutMessage.MessageType> log)
        {
            FileInfo file = new(source);
            if (File.Exists(destination) && !string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            {
                destination = FileSystemHelper.GetFreeNumberedPath(destination);
            }

            bool failed = false;
            try
            {
                log(isRenameOperation ? $"Renaming \"{file.Name}\" to " : $"Moving {file.FullName} to ", MediaScoutMessage.MessageType.Task);
                file = FileSystemHelper.MoveFile(file, destination, overwrite);
            }
            catch (Exception ex)
            {
                log(ex.Message, MediaScoutMessage.MessageType.TaskError);
                failed = true;
            }

            if (file.FullName == destination)
            {
                log(isRenameOperation ? file.Name : file.DirectoryName!, MediaScoutMessage.MessageType.TaskResult);
            }
            else if (!failed)
            {
                log("Canceled", MediaScoutMessage.MessageType.TaskError);
            }

            return file;
        }
    }
}
