using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace MediaScout.Helpers
{
    /// <summary>
    /// The TV and Movie folder monitors: one <see cref="FileSystemWatcher"/> each over its drop box, switched on and off from
    /// Settings, and the handlers that start a Process run for whatever lands in the folder. The window that hosts them only
    /// forwards the settings calls; the claim rules live in <see cref="DropBox"/>.
    /// </summary>
    internal sealed class DropBoxMonitor
    {
        private readonly Dispatcher _dispatcher;
        private readonly DropBox _dropBox;
        private readonly Func<IReadOnlyCollection<string>> _allowedFileTypes;
        private readonly Func<DirectoryInfo, FileInfo, string?, int, Task<bool>> _processTVFile;
        private readonly Func<DirectoryInfo, FileInfo?, string?, Task<bool>> _processMovie;
        private readonly Func<MediaScoutMessage.Message> _message;

        private FileSystemWatcher? _tvWatcher;
        private FileSystemWatcher? _movieWatcher;

        public DropBoxMonitor(
            Dispatcher dispatcher,
            DropBox dropBox,
            Func<IReadOnlyCollection<string>> allowedFileTypes,
            Func<DirectoryInfo, FileInfo, string?, int, Task<bool>> processTVFile,
            Func<DirectoryInfo, FileInfo?, string?, Task<bool>> processMovie,
            Func<MediaScoutMessage.Message> message)
        {
            _dispatcher = dispatcher;
            _dropBox = dropBox;
            _allowedFileTypes = allowedFileTypes;
            _processTVFile = processTVFile;
            _processMovie = processMovie;
            _message = message;
        }

        public void SetTVEnabled(bool enabled)
        {
            _tvWatcher ??= CreateWatcher(Properties.Settings.Default.TVDropBoxLocation, TVChanged);
            _tvWatcher.EnableRaisingEvents = enabled;

            Properties.Settings.Default.TVFSWatcher = enabled;
            Properties.Settings.Default.Save();
        }

        public void SetMovieEnabled(bool enabled)
        {
            _movieWatcher ??= CreateWatcher(Properties.Settings.Default.MovieDropBoxLocation, MovieChanged);
            _movieWatcher.EnableRaisingEvents = enabled;

            Properties.Settings.Default.MovieFSWatcher = enabled;
            Properties.Settings.Default.Save();
        }

        // A watcher's Path is only set when it is first built, so changing the drop box folder in Settings while it is running
        // has to point it at the new folder explicitly.
        public void TVPathChanged(string newPath)
        {
            if (_tvWatcher != null)
            {
                Repoint(_tvWatcher, newPath, Properties.Settings.Default.TVFSWatcher);
            }
        }

        public void MoviePathChanged(string newPath)
        {
            if (_movieWatcher != null)
            {
                Repoint(_movieWatcher, newPath, Properties.Settings.Default.MovieFSWatcher);
            }
        }

        private static FileSystemWatcher CreateWatcher(string path, FileSystemEventHandler handler)
        {
            FileSystemWatcher watcher = new()
            {
                Path = path,
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.DirectoryName
            };
            watcher.Created += handler;
            watcher.Changed += handler;
            return watcher;
        }

        // A watcher cannot point at a blank or missing folder (setting Path throws), so while the box holds one the watcher is
        // paused; it resumes, if monitoring is ticked, as soon as the box names a real folder again.
        private static void Repoint(FileSystemWatcher watcher, string newPath, bool monitoringOn)
        {
            if (Directory.Exists(newPath))
            {
                watcher.Path = newPath;
                watcher.EnableRaisingEvents = monitoringOn;
            }
            else
            {
                watcher.EnableRaisingEvents = false;
            }
        }

        private void Report(string text, MediaScoutMessage.MessageType type) => _message()(text, type, Models.TranscriptContext.None);

        // Both handlers fire on a ThreadPool callback thread (FileSystemWatcher's own thread, not the UI thread), so the whole
        // chain - including any modal dialog from SearchForIdAsync - is marshaled onto the UI thread's async context. There is no
        // error isolation on this path otherwise, so an unhandled exception is caught rather than crashing the app.
        private void TVChanged(object sender, FileSystemEventArgs e) =>
            _dispatcher.InvokeAsync(async () =>
            {
                bool claimed = false;
                try
                {
                    //If it doesn't exist as directory then its is a file
                    if (!Directory.Exists(e.FullPath))
                    {
                        FileInfo fileInfo = new(e.FullPath);

                        //Make sure its an acceptable filetype, still there, not already being processed (a new file raises several events) and not in use
                        if (AllowedFileTypes.Contains(_allowedFileTypes(), fileInfo.Extension) && (claimed = _dropBox.TryClaim(e.FullPath)) && !DropBox.FileInUse(e.FullPath))
                        {
                            Report(string.Format("Autorun: {0}", e.FullPath), MediaScoutMessage.MessageType.Task);

                            (DirectoryInfo seriesDirectoryInfo, string? showName, int seasonNumber) = DropBox.ResolveTVPlacement(
                                fileInfo, Properties.Settings.Default.SeasonFolderName, Properties.Settings.Default.SpecialsFolderName, Properties.Settings.Default.TVDropBoxLocation);
                            _tvWatcher!.EnableRaisingEvents = false;
                            try
                            {
                                await _processTVFile(seriesDirectoryInfo, fileInfo, showName, seasonNumber);
                            }
                            finally
                            {
                                // Even when the run fails, monitoring carries on (unless it was switched off meanwhile).
                                _tvWatcher.EnableRaisingEvents = Properties.Settings.Default.TVFSWatcher && Directory.Exists(_tvWatcher.Path);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Report(ex.Message, MediaScoutMessage.MessageType.Error);
                }
                finally
                {
                    _dropBox.Release(e.FullPath, claimed);
                }
            });

        private void MovieChanged(object sender, FileSystemEventArgs e) =>
            _dispatcher.InvokeAsync(async () =>
            {
                bool claimed = false;
                try
                {
                    //If it doesn't exist as directory then its is a file
                    if (!Directory.Exists(e.FullPath))
                    {
                        FileInfo fileInfo = new(e.FullPath);

                        //Make sure its an acceptable filetype, still there, not already being processed (a new file raises several events) and not in use
                        if (AllowedFileTypes.Contains(_allowedFileTypes(), fileInfo.Extension) && (claimed = _dropBox.TryClaim(e.FullPath)) && !DropBox.FileInUse(e.FullPath))
                        {
                            Report(string.Format("Autorun: {0}", e.FullPath), MediaScoutMessage.MessageType.Task);

                            string? movieName = (fileInfo.Directory!.FullName != Properties.Settings.Default.MovieDropBoxLocation) ? fileInfo.Directory.Name : null;
                            await ProcessMovieWithMonitoringPaused(fileInfo.Directory, fileInfo, movieName);
                        }
                    }
                    else //It is a Directory
                    {
                        DirectoryInfo directoryInfo = new(e.FullPath);
                        if (directoryInfo.Parent!.FullName == Properties.Settings.Default.MovieDropBoxLocation && (claimed = _dropBox.TryClaim(e.FullPath)))
                        {
                            Report(string.Format("Autorun: {0}", e.FullPath), MediaScoutMessage.MessageType.Task);
                            await ProcessMovieWithMonitoringPaused(directoryInfo, null, directoryInfo.Name);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Report(ex.Message, MediaScoutMessage.MessageType.Error);
                }
                finally
                {
                    _dropBox.Release(e.FullPath, claimed);
                }
            });

        // The run renames files inside the watched folder, so the watcher is switched off for its duration.
        private async Task ProcessMovieWithMonitoringPaused(DirectoryInfo directory, FileInfo? file, string? movieName)
        {
            _movieWatcher!.EnableRaisingEvents = false;
            try
            {
                await _processMovie(directory, file, movieName);
            }
            finally
            {
                _movieWatcher.EnableRaisingEvents = Properties.Settings.Default.MovieFSWatcher && Directory.Exists(_movieWatcher.Path);
            }
        }
    }
}
