using System;
using System.IO;
using System.Text.RegularExpressions;
using MediaScout.GUITypes;
using Microsoft.VisualBasic.FileIO;

namespace MediaScout.Helpers
{
    // The file-deletion mechanics behind "Strip" (TVShowListViewModel/MovieListViewModel's
    // StripSelectedX/StripMultipleX commands, and MainWindow.EmptyCache/StripSelectedActorThumb).
    // Extracted as a static, non-DI helper - rather than living on either ViewModel - because
    // StripDirectory is also called by EmptyCache, which has nothing to do with Strip's own UI.
    // Every caller supplies its own logging callback (MediaScoutMessage.Message) instead of this
    // class holding a reference to any one owner. The context argument on each log(...) call is
    // always null - the callback is always one of the ViewModels' own Log wrappers, which fall back
    // to that ViewModel's current TranscriptContext field when passed null, so callers don't need to
    // thread a context value through this static class at all.
    public static class StripHelper
    {
        // quoteName defaults false since most callers pass a fixed technical filename (e.g.
        // "folder.jpg") that reads no clearer in quotes - callers naming a real item (e.g. a
        // person's own display name) opt in with quoteName: true.
        public static void StripFile(string name, string path, MediaScoutMessage.Message log, bool quoteName = false)
        {
            if (File.Exists(path))
            {
                log(String.Format(quoteName ? "Deleting \"{0}\"" : "Deleting {0}", name), MediaScoutMessage.MessageType.Task, null);
                try
                {
                    FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                }
                catch (Exception ex)
                {
                    log(ex.Message, MediaScoutMessage.MessageType.TaskError, null);
                }
                log("Done", MediaScoutMessage.MessageType.TaskResult, null);
            }
        }

        public static void StripDirectory(string name, string path, MediaScoutMessage.Message log, bool quoteName = false)
        {
            if (Directory.Exists(path))
            {
                log(String.Format(quoteName ? "Deleting \"{0}\"" : "Deleting {0}", name), MediaScoutMessage.MessageType.Task, null);
                try
                {
                    FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                }
                catch (Exception ex)
                {
                    log(ex.Message, MediaScoutMessage.MessageType.TaskError, null);
                }
                log("Done", MediaScoutMessage.MessageType.TaskResult, null);
            }
        }

        // Removes the numbered poster/backdrop/banner variants ("folder1.jpg", "fanart2.jpg",
        // etc.) that MovieScout/TVScout write when "download all posters/backdrops/banners" is
        // enabled (Scouts/MovieScout.cs, Scouts/TVScout.cs) - the base file (e.g. "folder.jpg")
        // is stripped separately by name above, but the numbered siblings aren't fixed filenames
        // so they need a pattern match. Anchored to the exact "{baseName}{digits}.jpg" shape the
        // app itself writes, so it can't catch a user's own similarly-named file.
        public static void StripNumberedVariants(string folderPath, string baseName, MediaScoutMessage.Message log)
        {
            if (!Directory.Exists(folderPath))
            {
                return;
            }

            Regex pattern = new($@"^{Regex.Escape(baseName)}\d+\.jpg$", RegexOptions.IgnoreCase);
            foreach (string filePath in Directory.GetFiles(folderPath))
            {
                string fileName = Path.GetFileName(filePath);
                if (pattern.IsMatch(fileName))
                {
                    StripFile(fileName, filePath, log);
                }
            }
        }

        // Removes every per-file XBMC thumb/fanart image in a folder, not just the pair for the
        // movie's currently-recognized video file(s). Those filenames are derived from the video
        // file's own name (MovieFile.StrippedFileName), so if the video was ever renamed (e.g. by
        // a prior reprocess under a different title/match) the old thumb/fanart is orphaned under
        // its old name and the single-file strip in StripSelectedMovieFile - which only knows the
        // *current* file's name - can never find it to delete it. Safe to sweep broadly here
        // because ".tbn" and "*_fanart.jpg" are extensions/suffixes this app's own
        // GetXBMCThumbFileName/GetXBMCBackdropFileName (Models/XML/MovieXML.cs) exclusively write,
        // and a Movie's folder holds only that one movie's files - unlike a TV Season folder,
        // which holds every episode's files together and so can't be swept this way without also
        // catching sibling episodes' still-current thumbnails.
        public static void StripOrphanedFileThumbs(string folderPath, MediaScoutMessage.Message log)
        {
            if (!Directory.Exists(folderPath))
            {
                return;
            }

            foreach (string filePath in Directory.GetFiles(folderPath, "*.tbn"))
            {
                StripFile(Path.GetFileName(filePath), filePath, log);
            }

            foreach (string filePath in Directory.GetFiles(folderPath, "*_fanart.jpg"))
            {
                StripFile(Path.GetFileName(filePath), filePath, log);
            }
        }

        // Pure file-deletion body only - the caller raises whatever ActorThumbChanged
        // notification is appropriate for its context (MainWindow's own event for the standalone
        // click path, or ActorThumbChangedMessage for the ViewModel-owned TV/Movie strip recursion).
        // Unconditional on SaveMyMoviesMeta/SaveXBMCMeta - Strip removes whatever's actually on
        // disk in either folder layout, regardless of which format is currently enabled for
        // writing (mirrors the same reasoning as StripMovieCoreAsync/StripTVShowCoreAsync above).
        public static void StripActorThumb(Person person, MediaScoutMessage.Message log)
        {
            string path;
            string name;

            name = "folder.jpg";
            path = Path.Combine(person.MyMoviesFolderPath!, name);
            StripFile(name, path, log);

            name = person.Name!;
            path = person.MyMoviesFolderPath!;
            StripDirectory(name, path, log, quoteName: true);

            name = person.XBMCFileName!;
            path = Path.Combine(person.XBMCFolderPath!, name);
            StripFile(name, path, log);
        }
    }
}
