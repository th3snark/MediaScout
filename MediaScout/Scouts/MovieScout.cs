using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Serialization;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.OpenSubtitles.Hashing;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.Enums;
using MediaScout.Extensions;
using MediaScout.Helpers;
using MediaScout.MetadataMapping;
using MediaScout.Models;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;
using MediaScout.Scouts.Enums;

namespace MediaScout.Scouts
{
    public partial class MovieScout
    {
        #region Private Fields

        private readonly ITMDBMetadataService _tmdbService;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;

        // The options in force: the global ones, or those overlaid with a title's own naming overrides while it is processed.
        private MovieScoutOptions _movieScoutOptions;
        private readonly MediaScoutMessage.Message _message;
        private readonly string _imagesByNameLocation;

        private PosterXML[]? _posterArray = null;
        private PosterXML[]? _backdropArray = null;

        // Set at the top of ProcessMovieDirectory/ProcessMovieFile (the two public entry points)
        // from _movieXML plus that call's own directory/file, and refined as processing descends
        // into a specific file - read automatically by Log(...). Safe as a mutable field because a
        // MovieScout instance is reused strictly sequentially across a whole batch (see
        // MovieScoutFactory), never concurrently.
        private TranscriptContext _context = TranscriptContext.None;

        private MovieXML _movieXML = null!;

        // Set true only when ResolveStreamDetailsAsync actually re-probed (vs. reusing a cached
        // value) - lets SaveMeta force a re-save even when the TMDB match itself is unchanged, since
        // SaveMeta's own matchChanged check has no way to know streamdetails changed underneath it.
        private bool _streamDetailsChanged = false;

        #endregion

        #region Construction

        public MovieScout(MovieScoutOptions movieScoutOptions, MediaScoutMessage.Message message, string imagesByNameLocation, ITMDBMetadataService tmdbService, IOpenSubtitlesMetadataService openSubtitlesService, ImageDownloadHelper imageDownloadHelper, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            (_movieScoutOptions, _baseOptions, _message, _imagesByNameLocation) = (movieScoutOptions, movieScoutOptions, message, imagesByNameLocation);

            _tmdbService = tmdbService;
            _openSubtitlesService = openSubtitlesService;
            _imageDownloadHelper = imageDownloadHelper;
            _subtitleDownloadHelper = subtitleDownloadHelper;
        }

        #endregion

        #region Public Properties

        public MovieXML MovieXML
        {
            get => _movieXML;
            set => _movieXML = value;
        }

        #endregion

        private void Log(string text, MediaScoutMessage.MessageType type) => _message(text, type, _context);

        // The factory-snapshotted global options; _movieScoutOptions is this (or a per-title overlay).
        private readonly MovieScoutOptions _baseOptions;

        // The name the movie's folder had when its directory run started (before any rename), for recognising a version label.
        private string? _priorFolderName;

        // Same contract as TVScout.ApplyTitleOverrides: re-resolved at each entry point because the
        // instance is reused across movies, and applied only while the movie is still matched to the
        // ID the overrides were saved for.
        private void ApplyTitleOverrides(string movieDirectory, bool logIgnored = false)
        {
            _movieScoutOptions = _baseOptions;

            TitleOverrides? overrides = TitleOverridesStore.Load(movieDirectory);
            switch (TitleOverridesStore.Evaluate(overrides, _movieXML?.ID))
            {
                case TitleOverridesStore.Status.Active:
                    _movieScoutOptions = _baseOptions.WithOverrides(overrides!);
                    break;
                case TitleOverridesStore.Status.InactiveDifferentMatch when logIgnored:
                    Log(String.Format("Naming overrides ignored: they were saved for a different match ({0}).", overrides!.TitleAtSave ?? overrides.MatchedId), MediaScoutMessage.MessageType.Task);
                    break;
            }
        }

        #region Proces Movie Directory

        public async Task<string> ProcessMovieDirectory(string movieDirectory, AsyncOperation? thread = null, Action<string>? onMetadataSaved = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            _context = new TranscriptContext(TranscriptMediaType.Movie, _movieXML.Title ?? _movieXML.OriginalTitle, FolderPath: movieDirectory);
            ApplyTitleOverrides(movieDirectory, logIgnored: true);

            // What the folder is called before it is renamed: a file named after it ("Heat (1995) - Final Cut.mkv") keeps its label.
            _priorFolderName = FileSystemHelper.GetDirectoryName(movieDirectory);

            // Must run before the directory rename below and before SaveMeta - both GetMovieFolderName()
            // (naming placeholders) and SaveMeta() (persistence) need _movieXML.StreamDetails already set.
            await ResolveStreamDetailsAsync(movieDirectory);

            (movieDirectory, string movieDirectoryName, bool directoryRenamed) = RenameMovieDirectory(movieDirectory);

            // The directory name is derived from the movie's title/year, so a rename here means
            // this is a genuine re-match to a different movie, not just a routine reprocess of an
            // unchanged one - any existing folder-level art was downloaded for the *previous*
            // match and is now wrong. Clear it so the poster/backdrop steps below (which
            // otherwise skip re-downloading a file that already exists) fetch fresh, correct art.
            if (directoryRenamed)
            {
                DeleteStaleFolderImages(movieDirectory);
            }

            SaveMeta(movieDirectory);

            // Metadata (title, genres, cast/crew list, etc.) is now on disk and the directory
            // rename (if any) is already resolved - let the caller refresh the UI-bound Movie's
            // Detail panel now instead of waiting for every poster/backdrop/actor/crew image below
            // to finish downloading too.
            onMetadataSaved?.Invoke(movieDirectoryName);

            await SaveMoviePostersAsync(movieDirectory, thread, cancellationToken);
            await SaveMovieBackdropsAsync(movieDirectory, thread, cancellationToken);
            await ProcessFilesInMovieDirectoryAsync(movieDirectory, thread);
            await SavePersonThumbsAsync(movieDirectory, thread, cancellationToken);

            return movieDirectoryName;
        }

        // Renames the movie's folder to match its title and year, when asked to. Returns the folder's path from now on, the name to
        // report for it ("d:" in front when it was merged into a folder that already existed), and whether it was renamed.
        private (string Directory, string DisplayName, bool Renamed) RenameMovieDirectory(string movieDirectory)
        {
            string name = FileSystemHelper.GetDirectoryName(movieDirectory);
            if (!_movieScoutOptions.RenameMovieFiles)
            {
                return (movieDirectory, name, false);
            }

            // A Plex edition tag on the folder ("Blade Runner (1982) {edition-Final Cut}") is kept, so the editions stay in folders of their
            // own instead of being merged into one.
            string newName = GetMovieFolderName() + (VersionLabels.FindEditionTag(name) is { } edition ? " " + edition : string.Empty);
            if (name == newName)
            {
                return (movieDirectory, name, false);
            }

            string newDirectory = Path.Combine(Path.GetDirectoryName(movieDirectory)!, newName);
            bool merged = FileSystemHelper.MergeDirectories(movieDirectory, newDirectory, _movieScoutOptions.OverWriteFiles);
            _context = _context with { FolderPath = newDirectory };
            return (newDirectory, merged ? "d:" + newName : newName, true);
        }

        private async Task SaveMoviePostersAsync(string movieDirectory, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            if (_movieScoutOptions.GetMoviePosters)
            {
                await SaveImage(movieDirectory, "folder.jpg", _posterArray, 0, MoviePosterType.Poster, thread);
            }

            if (!_movieScoutOptions.DownloadAllMoviePosters)
            {
                return;
            }

            await DownloadAllImagesAsync("Posters", false, movieDirectory, i => [$"folder{i}.jpg"], MoviePosterType.Poster, thread, cancellationToken);
        }

        private async Task SaveMovieBackdropsAsync(string movieDirectory, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            if (_movieScoutOptions.GetMoviePosters)
            {
                // fanart.jpg is the generic backdrop filename - saved unconditionally alongside
                // folder.jpg regardless of metadata format, same as the poster. backdrop.jpg is an
                // additional MyMovies-specific copy, only written when that format is enabled.
                await SaveImage(movieDirectory, "fanart.jpg", _backdropArray, 0, MoviePosterType.Backdrop, thread);

                if (_movieScoutOptions.SaveMyMoviesMeta)
                {
                    await SaveImage(movieDirectory, "backdrop.jpg", _backdropArray, 0, MoviePosterType.Backdrop, thread);
                }
            }

            if (!_movieScoutOptions.DownloadAllMovieBackdrops)
            {
                return;
            }

            await DownloadAllImagesAsync("Backdrops", true, movieDirectory, BackdropFileNames, MoviePosterType.Backdrop, thread, cancellationToken);
        }

        // The numbered backdrop files saved for the formats that are switched on.
        private IEnumerable<string> BackdropFileNames(int index)
        {
            if (_movieScoutOptions.SaveXBMCMeta)
            {
                yield return $"fanart{index}.jpg";
            }

            if (_movieScoutOptions.SaveMyMoviesMeta)
            {
                yield return $"backdrop{index}.jpg";
            }
        }

        // Saves every poster (or backdrop) TMDb has for the movie, fetching the list the first time it is needed.
        private async Task DownloadAllImagesAsync(string label, bool backdrop, string directory, Func<int, IEnumerable<string>> fileNamesFor, MoviePosterType imageType, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            Log($"Downloading All {label}", MediaScoutMessage.MessageType.Task);

            PosterXML[]? images = backdrop ? _backdropArray : _posterArray;
            if (images == null)
            {
                images = (await _tmdbService.GetMovieImagesAsync(int.Parse(_movieXML.ID!), cancellationToken)).ToPosterArray(backdrop, LanguageHelper.GetLanguageAbbreviation());
                if (backdrop)
                {
                    _backdropArray = images;
                }
                else
                {
                    _posterArray = images;
                }
            }

            if (images == null || images.Length == 0)
            {
                Log($"No {label} Found", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            for (int i = 0; i < images.Length; i++)
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                foreach (string fileName in fileNamesFor(i))
                {
                    await SaveImage(directory, fileName, images, i, imageType, thread);
                }
            }
        }

        private async Task ProcessFilesInMovieDirectoryAsync(string movieDirectory, AsyncOperation? thread)
        {
            foreach (FileInfo fileInfo in new DirectoryInfo(movieDirectory).GetFiles().Where(file => AllowedFileTypes.Contains(_movieScoutOptions.AllowedFileTypes, file.Extension)))
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                await ProcessMovieFile(movieDirectory, fileInfo, true, thread);
            }
        }

        // Saves the actors' and crew's thumbnails where the enabled formats expect them: a hidden ".actors" folder beside the movie
        // for XBMC, and the shared ImagesByName folder for MyMovies.
        private async Task SavePersonThumbsAsync(string movieDirectory, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            if (!_movieScoutOptions.SaveMovieActors && !_movieScoutOptions.SaveMovieCrew)
            {
                return;
            }

            string personTypesLabel = ListHelper.BuildPersonTypesLabel(_movieScoutOptions.SaveMovieActors, _movieScoutOptions.SaveMovieCrew);

            if (_movieScoutOptions.SaveXBMCMeta)
            {
                await SaveXbmcPersonThumbsAsync(movieDirectory, personTypesLabel, thread, cancellationToken);
            }

            if (_movieScoutOptions.SaveMyMoviesMeta && _movieScoutOptions.ImagesByNameEnabled)
            {
                await SaveImagesByNamePersonThumbsAsync(personTypesLabel, thread, cancellationToken);
            }
        }

        // XBMC keeps the thumbnails in a hidden ".actors" folder beside the movie.
        private async Task SaveXbmcPersonThumbsAsync(string movieDirectory, string personTypesLabel, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            string folderName = new PersonXML().GetXBMCDirectory();
            Log(String.Format("Saving {0} Thumb Images in {1}", personTypesLabel, folderName), MediaScoutMessage.MessageType.Task);
            if (_movieXML.Persons.Count == 0)
            {
                Log(String.Format("No {0} Found", personTypesLabel), MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            string thumbFolder = Path.Combine(movieDirectory, folderName);
            FileSystemHelper.CreateHiddenFolderIfMissing(thumbFolder);
            await SavePersonThumbListAsync("Saving Thumb Image for {0} ({1})", person => Path.Combine(thumbFolder, person.GetXBMCFileName()), thread, cancellationToken);
        }

        // MyMovies keeps them in one shared ImagesByName folder, a subfolder per person.
        private async Task SaveImagesByNamePersonThumbsAsync(string personTypesLabel, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            Log(String.Format("Saving {0} Thumb Images in ImagesByName", personTypesLabel), MediaScoutMessage.MessageType.Task);
            if (String.IsNullOrEmpty(_imagesByNameLocation))
            {
                Log("ImagesByName Location Not Defined", MediaScoutMessage.MessageType.TaskError);
                return;
            }

            if (_movieXML.Persons.Count == 0)
            {
                Log(String.Format("No {0} Found", personTypesLabel), MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            await SavePersonThumbListAsync("Saving Thumb of {0} ({1})", person => Path.Combine(_imagesByNameLocation, person.GetMyMoviesDirectory(), person.GetMyMoviesFileName()), thread, cancellationToken);
        }

        // One thumbnail per wanted person (actors and crew as the options say), downloaded unless it is already there and an update
        // was not asked for.
        private async Task SavePersonThumbListAsync(string logFormat, Func<PersonXML, string> thumbPathFor, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            foreach (PersonXML personXML in ListHelper.DistinctByPerson(_movieXML.Persons))
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                bool isCrew = personXML.Type == "Crew";
                if (isCrew ? !_movieScoutOptions.SaveMovieCrew : !_movieScoutOptions.SaveMovieActors)
                {
                    continue;
                }

                Log(String.Format(logFormat, personXML.Name, isCrew ? "Crew" : "Cast"), MediaScoutMessage.MessageType.Task);

                string thumbPath = thumbPathFor(personXML);
                if (!File.Exists(thumbPath) || _movieScoutOptions.ForceUpdate)
                {
                    await EnsurePersonThumbResolvedAsync(personXML, cancellationToken);
                    if (!String.IsNullOrEmpty(personXML.Thumb))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(thumbPath)!);
                        await _imageDownloadHelper.DownloadToFileAsync(personXML.Thumb, thumbPath, thread?.Cts.Token ?? default);
                    }
                }

                Log("Done", MediaScoutMessage.MessageType.TaskResult);
            }
        }

        #endregion

        #region Process Movie File

        public async Task<string?> ProcessMovieFile(string movieDirectory, FileInfo fileInfo, bool isInsideMovieFolder, AsyncOperation? thread = null)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, _movieXML.Title ?? _movieXML.OriginalTitle, FolderPath: movieDirectory, FileName: fileInfo.Name);
            ApplyTitleOverrides(movieDirectory);

            if (_movieScoutOptions.MoveMovieFiles && !isInsideMovieFolder)
            {
                string movieFolder = Path.Combine(movieDirectory, GetMovieFolderName());
                Directory.CreateDirectory(movieFolder);
                _context = _context with { FolderPath = movieFolder };

                FileInfo oldFileInfo = new(fileInfo.FullName);

                // A different file of the same name may already be in the movie's folder: keep both ("Name #2.ext").
                string newFilePath = FileSystemHelper.GetFreeNumberedPath(Path.Combine(movieFolder, fileInfo.Name));
                fileInfo = MoveFile(fileInfo.FullName, newFilePath, false);
                if (fileInfo.FullName == newFilePath)
                {
                    MoveRelatedFiles(oldFileInfo, movieFolder);
                    return await ProcessMovieDirectory(movieFolder, thread);
                }
            }

            return await RenameAndRefreshMovieFile(fileInfo, thread);
        }

        #endregion

        #region Rename and Refresh Movie File

        // Shared by ProcessMovieFile (originally-unsorted files) and ProcessMovieDirectory
        // (already-sorted files being reprocessed) - renames the video file to match the current
        // title if needed, and refreshes its per-file thumb/backdrop so they never end up sitting
        // under a name that claims to be current while still holding a previous match's content.
        private async Task<string?> RenameAndRefreshMovieFile(FileInfo fileInfo, AsyncOperation? thread = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            if (thread != null && thread.IsCurrentItemCancellationRequested) { return null; }

            _context = _context with { FileName = fileInfo.Name };

            Log("Processing File: \"" + fileInfo.Name + "\"", MediaScoutMessage.MessageType.Task);

            MovieType movieType = GetMovieFileType(fileInfo);
            Log(movieType.ToString().Replace("_", " "), MediaScoutMessage.MessageType.TaskResult);

            await ReadTechnicalInfoIfNeededAsync(fileInfo, movieType);

            if (_movieScoutOptions.RenameMovieFiles)
            {
                fileInfo = RenameMovieFile(fileInfo, movieType);
            }

            if (_movieScoutOptions.GetMovieFilePosters && _movieScoutOptions.SaveXBMCMeta)
            {
                string baseName = fileInfo.Name.Replace(fileInfo.Extension, "");
                await SaveImage(fileInfo.DirectoryName!, _movieXML.GetXBMCThumbFileName(baseName), _posterArray, 0, MoviePosterType.FilePoster, thread);
                await SaveImage(fileInfo.DirectoryName!, _movieXML.GetXBMCBackdropFileName(baseName), _backdropArray, 0, MoviePosterType.FileBackdrop, thread);
            }

            // Not attempted in a build without an OpenSubtitles application key (one built from source).
            if (_movieScoutOptions.DownloadSubtitles && OpenSubtitlesAccess.Available)
            {
                try
                {
                    await DownloadSubtitlesAsync(fileInfo, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log("Unable to download subtitles: " + ex.Message, MediaScoutMessage.MessageType.TaskError);
                }
            }

            return fileInfo.Name;
        }

        // Only needed when ProcessMovieDirectory's own eager probe (top of that method) never
        // ran for this movie - i.e. the "Process Selected Movie File" path, which goes straight
        // to RenameAndRefreshMovieFile without going through ProcessMovieDirectory/SaveMeta. Feeds the file
        // rename placeholders; not persisted here (SaveMeta is never called on this path,
        // matching the pre-existing Title/Year behavior on the same path).
        private async Task ReadTechnicalInfoIfNeededAsync(FileInfo fileInfo, MovieType movieType)
        {
            if (_movieScoutOptions.FetchTechnicalInfo && _movieXML.StreamDetails == null &&
                (movieType == MovieType.SingleFileRip || movieType == MovieType.MultiFileRip))
            {
                try
                {
                    StreamDetailsXML? cachedStreamDetails = LoadCachedStreamDetails(fileInfo.DirectoryName!);

                    if (!FFmpegProvisioningHelper.IsProvisioned())
                    {
                        Log("Downloading FFmpeg (one-time setup)", MediaScoutMessage.MessageType.Task);
                    }

                    Log("Reading Technical Info for \"" + fileInfo.Name + "\"", MediaScoutMessage.MessageType.Task);

                    bool isCacheHit = !_movieScoutOptions.ForceUpdate && cachedStreamDetails != null && cachedStreamDetails.SourceFileSizeBytes == fileInfo.Length;
                    _movieXML.StreamDetails = await VideoTechInfoHelper.ResolveAsync(fileInfo.FullName, cachedStreamDetails, _movieScoutOptions.ForceUpdate);

                    Log(isCacheHit ? "Using Cached Technical Info" : "Done", MediaScoutMessage.MessageType.TaskResult);
                }
                catch (Exception ex)
                {
                    Log("Unable to read technical info: " + ex.Message, MediaScoutMessage.MessageType.TaskWarning);
                }
            }
        }

        // Renames a movie file to the name the naming format gives it, and moves the files that belong with it (subtitles, XBMC
        // images) along. Only main videos, trailers and samples are renamed. Returns the file as it is afterwards.
        private FileInfo RenameMovieFile(FileInfo fileInfo, MovieType movieType)
        {
            if (movieType is not (MovieType.SingleFileRip or MovieType.MultiFileRip or MovieType.Trailer or MovieType.Sample))
            {
                return fileInfo;
            }

            FileInfo oldFileInfo = new(fileInfo.FullName);
            string formattedName = NamingFormatter.FormatFileName(_movieScoutOptions.MovieFileNameFormat!, GetNamingFormatArgs(), _movieScoutOptions.FileNameReplaceChar);
            string newName = formattedName + KeptVersionLabel(fileInfo, movieType, formattedName) + KindSuffix(movieType, fileInfo);

            // Nothing to do when the file already has that name, or is already a numbered duplicate of it ("Name #2.mkv").
            string newPath = Path.Combine(fileInfo.DirectoryName!, newName + fileInfo.Extension);
            if (fileInfo.Name == newName + fileInfo.Extension
                || (File.Exists(newPath) && FileSystemHelper.IsNumberedDuplicateName(fileInfo.Name, newName, fileInfo.Extension)))
            {
                return fileInfo;
            }

            // A video file must never be silently deleted just because another video file's computed name lands on the same
            // path - OverWriteFiles governs metadata/image overwrites elsewhere, but must never be able to make one piece of
            // media destroy another. If the computed name is already taken by a different file, a "#2", "#3", ... suffix is
            // used instead - unconditionally, regardless of movie type or the OverWriteFiles setting.
            (string finalName, newPath) = FileSystemHelper.FindUnusedVideoName(fileInfo.DirectoryName!, newName, fileInfo.Extension, fileInfo.FullName);
            if (FileSystemHelper.IsTakenByAnotherFile(newPath, fileInfo.FullName))
            {
                Log(String.Format("Could not find a free name for \"{0}\" - leaving it as is", fileInfo.Name), MediaScoutMessage.MessageType.Warning);
                return fileInfo;
            }

            FileInfo renamedFileInfo = MoveFile(fileInfo.FullName, newPath, true);
            if (renamedFileInfo.FullName == fileInfo.FullName)
            {
                return fileInfo;
            }

            _context = _context with { FileName = renamedFileInfo.Name };
            RenameRelatedFiles(oldFileInfo, finalName);
            return renamedFileInfo;
        }

        // The version or edition label a main video already carries, so a second cut in the same folder keeps its name instead of
        // becoming "Name #2": " - Final Cut" after the name of its folder or title (Jellyfin and Emby), or Plex's "{edition-Final Cut}".
        private string KeptVersionLabel(FileInfo fileInfo, MovieType movieType, string formattedName)
        {
            if (movieType is not (MovieType.SingleFileRip or MovieType.MultiFileRip))
            {
                return string.Empty;
            }

            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            if (movieType == MovieType.MultiFileRip)
            {
                baseName = SplitFileNames.WithoutTrailingToken(baseName);
            }

            string?[] knownNames = [fileInfo.Directory?.Name, _priorFolderName, formattedName, _movieXML.Title, $"{_movieXML.Title} ({_movieXML.Year})"];
            return VersionLabels.FindMovieFileLabel(baseName, knownNames) ?? string.Empty;
        }

        // What is added to a movie file's name to tell it apart: the part of a multi-file rip, or that it is a trailer or sample.
        // A "cd1" part is written " - CD1" as it always has been; any other split token (part1, pt2, disc1, dvd1, disk-a) is kept as
        // the user wrote it, because it is the token the players stack by.
        private string KindSuffix(MovieType movieType, FileInfo fileInfo) => movieType switch
        {
            MovieType.MultiFileRip => DiscNumberDotRegex().Match(fileInfo.Name) is { Success: true } disc
                ? " - CD" + int.Parse(disc.Groups[1].Value)
                : SplitFileNames.FindSplitToken(fileInfo, _movieScoutOptions.AllowedFileTypes, _movieXML.Title) is { } token ? " - " + token : " - CD-1",
            MovieType.Trailer => " - Trailer",
            MovieType.Sample => " - Sample",
            _ => string.Empty,
        };

        #endregion

        #region Download Subtitles

        // AutoSelectSubtitle mirrors AutoSelectMovieTitle's shape, but MovieScout (unlike the
        // ViewModel layer that owns AutoSelectMovieTitle's manual fallback) has no dialog access at
        // all - so when it's off, the only correct behavior here is to skip rather than guess.
        // Skipping is also what naturally keeps this feature silent during Process All/Fetch All:
        // there is structurally no prompt this method could ever show.
        private async Task DownloadSubtitlesAsync(FileInfo fileInfo, CancellationToken cancellationToken)
        {
            Log("Searching for Subtitles", MediaScoutMessage.MessageType.Task);

            if (string.IsNullOrEmpty(_movieXML.IMDBID) && string.IsNullOrEmpty(_movieXML.ID))
            {
                Log("No IMDb/TMDb ID to search by, skipping", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            if (!_movieScoutOptions.AutoSelectSubtitle)
            {
                Log("Auto-selection is disabled, skipping automatic download", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            string[] languages = _movieScoutOptions.SubtitleLanguages is { Length: > 0 } ? _movieScoutOptions.SubtitleLanguages : ["en"];
            string? movieHash = await TryComputeMovieHashAsync(fileInfo.FullName);

            SubtitleSearchResponse response;
            try
            {
                response = await _openSubtitlesService.SearchSubtitlesAsync(SubtitleSearchQueryHelper.BuildForMovie(_movieXML, movieHash, languages), cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            if (response.Data == null || response.Data.Count == 0)
            {
                Log("No subtitles found", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            Log(String.Format("Found {0} result(s)", response.Data.Count), MediaScoutMessage.MessageType.TaskResult);

            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(fileInfo.DirectoryName!, _movieScoutOptions.SubtitleStorageLocation, _movieScoutOptions.CustomSubtitleFolder);
            double? localFrameRate = _movieXML.StreamDetails?.FrameRate;

            foreach (string languageCode in languages)
            {
                var languageCandidates = response.Data.Where(s => string.Equals(s.Attributes?.Language, languageCode, StringComparison.OrdinalIgnoreCase)).ToList();

                await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Full, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);

                if (_movieScoutOptions.DownloadForcedSubtitles)
                {
                    await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Forced, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);
                }

                if (_movieScoutOptions.DownloadSdhSubtitles)
                {
                    await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Sdh, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);
                }
            }
        }

        // A locked/unreadable file shouldn't block the whole subtitle search - the query still works
        // via IMDB/TMDB id alone, just without the hash-match guarantee.
        private async Task<string?> TryComputeMovieHashAsync(string videoFilePath)
        {
            try
            {
                return await OpenSubtitlesHasher.ComputeHashAsync(videoFilePath);
            }
            catch (Exception ex)
            {
                Log(String.Format("Could not compute file hash for subtitle matching: {0}", ex.Message), MediaScoutMessage.MessageType.TaskWarning);
                return null;
            }
        }

        private async Task DownloadSubtitleVariantAsync(IEnumerable<Subtitle> languageCandidates, string languageCode, SubtitleVariant variant, string baseName, string sidecarDirectory, string ownerVideoFullPath, double? localFrameRate, CancellationToken cancellationToken)
        {
            Subtitle? best = SubtitleSelectionHelper.SelectBestMatch(languageCandidates, variant, _movieScoutOptions.SubtitleExcludeMachineTranslated, localFrameRate);
            if (best?.Attributes?.Files == null || best.Attributes.Files.Count == 0)
            {
                Log(String.Format("Searching for {0} Subtitle ({1})", variant, languageCode), MediaScoutMessage.MessageType.Task);
                Log("No matching result found for this language", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            await _subtitleDownloadHelper.DownloadCandidateAsync(
               best, languageCode, variant, baseName, sidecarDirectory, ownerVideoFullPath,
               _movieScoutOptions.AllowedSubtitles!, _movieScoutOptions.SubtitleStorageLocation, _movieScoutOptions.CustomSubtitleFolder, Log, cancellationToken);
        }

        #endregion

        #region Private Move and Rename Related File Functions

        private void RenameRelatedFiles(FileInfo fileInfo, string newName)
        {
            RenameSubtitle(fileInfo, newName);
            RenameXBMCMeta(fileInfo, newName);
        }

        private void MoveRelatedFiles(FileInfo fileInfo, string newPath)
        {
            MoveSubtitle(fileInfo, newPath);
            MoveXBMCMeta(fileInfo, newPath);
        }

        #endregion

        #region Private Move and Rename Subtitle Functions

        // Handles both the legacy flat sidecar ("Movie.srt") and language/flag-tagged downloaded
        // subtitles ("Movie.en.forced.srt") via SubtitleSidecarHelper, and resolves whichever
        // directory actually holds them (next to the video, or the shared CustomSubtitleFolder) rather
        // than assuming next-to-video.
        private void RenameSubtitle(FileInfo fileInfo, string newName)
        {
            string oldBaseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(fileInfo.DirectoryName!, _movieScoutOptions.SubtitleStorageLocation, _movieScoutOptions.CustomSubtitleFolder);

            // Materialized before moving anything - MoveFile mutates sidecarDirectory, and continuing
            // to pull from a live Directory.EnumerateFiles walk while its own target directory changes
            // underneath it is undefined behavior.
            foreach (var (source, destinationFileName) in SubtitleSidecarHelper.ComputeRenamedSidecars(sidecarDirectory, oldBaseName, newName, _movieScoutOptions.AllowedSubtitles!).ToList())
            {
                string dest = Path.Combine(sidecarDirectory, destinationFileName);
                MoveFile(source.FullName, dest, true);
            }
        }

        private void MoveSubtitle(FileInfo fileInfo, string newPath)
        {
            // In Custom folder mode a subtitle sidecar lives in one shared library-wide folder rather
            // than next to the video, so relocating the video's own folder never needs to move it too -
            // but only once a folder is actually configured; otherwise ResolveSidecarDirectory has
            // fallen back to next-to-video, and the sidecar genuinely does need to move with it.
            if (SubtitleSidecarHelper.IsUsingCustomFolder(_movieScoutOptions.SubtitleStorageLocation, _movieScoutOptions.CustomSubtitleFolder))
            {
                return;
            }

            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);

            // Materialized for the same reason as RenameSubtitle above - moving a file out of the
            // directory being enumerated mutates it mid-walk.
            foreach (var (source, destinationFileName) in SubtitleSidecarHelper.ComputeMovedSidecars(fileInfo.DirectoryName!, baseName, _movieScoutOptions.AllowedSubtitles!).ToList())
            {
                string dest = Path.Combine(newPath, destinationFileName);
                MoveFile(source.FullName, dest, false);
            }
        }

        #endregion

        #region Private Move and Rename XBMC Meta Functions

        // Deliberately deletes rather than renames: the thumb/backdrop content reflects whatever
        // movie this file was matched to *before* this rename, which is exactly what's changing -
        // carrying it forward under the new name would leave the wrong image sitting under a name
        // that now claims to be current. Deleting it lets the Save Movie File Poster/Backdrop
        // steps that follow this rename (which otherwise skip a file that already exists) download
        // fresh, correct-content images instead.
        private void RenameXBMCMeta(FileInfo fileInfo, string newName)
        {
            MovieXML movieXML = new();
            DeleteStaleFile(movieXML.GetXBMCThumbFilePath(fileInfo.DirectoryName!, fileInfo.Name.Replace(fileInfo.Extension, "")));
            DeleteStaleFile(movieXML.GetXBMCBackdropFilePath(fileInfo.DirectoryName!, fileInfo.Name.Replace(fileInfo.Extension, "")));
        }

        private void MoveXBMCMeta(FileInfo fileInfo, string newPath)
        {
            MovieXML movieXML = new();
            string baseName = fileInfo.Name.Replace(fileInfo.Extension, "");
            MoveIfPresent(movieXML.GetXBMCThumbFilePath(fileInfo.DirectoryName!, baseName), movieXML.GetXBMCThumbFilePath(newPath, baseName));
            MoveIfPresent(movieXML.GetXBMCBackdropFilePath(fileInfo.DirectoryName!, baseName), movieXML.GetXBMCBackdropFilePath(newPath, baseName));
        }

        // Moves a file that belongs with a movie file along with it, when there is one.
        private void MoveIfPresent(string source, string destination)
        {
            if (File.Exists(source))
            {
                MoveFile(source, destination, false);
            }
        }

        #endregion

        #region Private Move and Rename File Function

        private FileInfo MoveFile(string src, string dest, bool isRenameOperation) =>
            ScoutFileMover.Move(src, dest, isRenameOperation, _movieScoutOptions.OverWriteFiles, Log);

        #endregion

        #region Private Delete Stale File Functions

        // Deletes a base image plus any numbered variant ("folder.jpg", "folder1.jpg", ...) that
        // DownloadAllMoviePosters/DownloadAllMovieBackdrops can produce, so a genuine re-match
        // doesn't leave any of a previous match's art behind for the Save Movie Poster/Backdrop
        // steps that follow to skip over.
        private void DeleteStaleImageFamily(string directory, string baseName)
        {
            DeleteStaleFile(Path.Combine(directory, baseName + ".jpg"));

            if (!Directory.Exists(directory))
            {
                return;
            }

            Regex pattern = new($@"^{Regex.Escape(baseName)}\d+\.jpg$", RegexOptions.IgnoreCase);
            foreach (string filePath in Directory.GetFiles(directory))
            {
                if (pattern.IsMatch(Path.GetFileName(filePath)))
                {
                    DeleteStaleFile(filePath);
                }
            }
        }

        private void DeleteStaleFolderImages(string movieDirectory)
        {
            if (_movieScoutOptions.GetMoviePosters)
            {
                DeleteStaleImageFamily(movieDirectory, "folder");
                DeleteStaleImageFamily(movieDirectory, "fanart");

                if (_movieScoutOptions.SaveMyMoviesMeta)
                {
                    DeleteStaleImageFamily(movieDirectory, "backdrop");
                }
            }
        }

        private void DeleteStaleFile(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    Log(String.Format("Removing outdated {0}", Path.GetFileName(path)), MediaScoutMessage.MessageType.Task);
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                catch (Exception ex)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
                }
            }
        }

        #endregion

        #region Private Helper Routines

        private string GetMovieFolderName() =>
            NamingFormatter.FormatFolderName(_movieScoutOptions.MovieFolderNameFormat!, GetNamingFormatArgs(), _movieScoutOptions.FileNameReplaceChar);

        // {0}=Title, {1}=Year (unchanged), {2}=Resolution, {3}=VideoCodec, {4}=AspectRatio,
        // {5}=AudioCodec, {6}=AudioChannels, {7}={tmdb-ID} tag, {8}=[tmdbid-ID] tag (appended so saved formats keep their indices) - null-guarded to "" so an un-probed movie (or
        // FetchTechnicalInfo disabled) doesn't throw if a naming pattern references these. Duration
        // deliberately has no naming placeholder - nobody names a file by its runtime; it's kept as a
        // Movie File panel display value only (GUITypes/Movie.cs's Duration property).
        private object?[] GetNamingFormatArgs()
        {
            StreamDetailsXML? streamDetails = _movieXML.StreamDetails;
            return new object?[]
            {
                _movieXML.Title,
                _movieXML.Year,
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetResolutionLabel(streamDetails.Height) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetVideoCodecDisplayName(streamDetails.VideoCodec) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAspectRatioLabel(streamDetails.AspectRatio) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAudioCodecDisplayName(streamDetails.AudioCodec) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAudioChannelsLabel(streamDetails.AudioChannels) : null),
                ProviderIdTags.TagsFor("tmdb", _movieXML.ID).Curly,
                ProviderIdTags.TagsFor("tmdb", _movieXML.ID).Square
            };
        }

        private MovieType GetMovieFileType(FileInfo fileInfo)
        {
            // Trailers, samples and the other suffix extras (-featurette, -deleted ...) are told apart by their name first: they are
            // never the film, so they are never renamed as it.
            switch (ExtraFileNames.Classify(fileInfo.Name))
            {
                case ExtraKind.Trailer:
                    return MovieType.Trailer;
                case ExtraKind.Sample:
                    return MovieType.Sample;
                case ExtraKind.Other:
                    return MovieType.Extras;
            }

            bool isSplit = DiscNumberRegex().IsMatch(fileInfo.Name) || SplitFileNames.FindSplitToken(fileInfo, _movieScoutOptions.AllowedFileTypes, _movieXML.Title) != null;
            return isSplit ? MovieType.MultiFileRip : MovieType.SingleFileRip;
        }

        // Largest eligible video file (excludes Trailer/Sample/Extras) - for multi-part CD1/CD2 rips this
        // deterministically represents the whole movie with one file's stream info, a documented
        // limitation of the movie-level (not per-file) StreamDetails model.
        private FileInfo? SelectPrimaryVideoFile(string movieDirectory)
        {
            if (_movieScoutOptions.AllowedFileTypes == null || !Directory.Exists(movieDirectory))
            {
                return null;
            }

            return new DirectoryInfo(movieDirectory).GetFiles()
                .Where(f => AllowedFileTypes.Contains(_movieScoutOptions.AllowedFileTypes, f.Extension))
                .Where(f =>
                {
                    MovieType type = GetMovieFileType(f);
                    return type == MovieType.SingleFileRip || type == MovieType.MultiFileRip;
                })
                .OrderByDescending(f => f.Length)
                .FirstOrDefault();
        }

        // Reads the EXISTING on-disk mymovies.xml directly - _movieXML itself is always a freshly
        // built object from a live TMDB call (see MetadataSearchService.GetMovieXmlAsync), never
        // merged with what's already saved, so it can never be used as the "what's cached" source.
        private StreamDetailsXML? LoadCachedStreamDetails(string movieDirectory)
        {
            string xmlPath = _movieXML.GetXMLFilePath(movieDirectory);
            if (!File.Exists(xmlPath))
            {
                return null;
            }

            try
            {
                XmlSerializer serializer = new(typeof(MovieXML));
                using StreamReader reader = new(xmlPath);
                return (serializer.Deserialize(reader) as MovieXML)?.StreamDetails;
            }
            catch
            {
                return null;
            }
        }

        private async Task ResolveStreamDetailsAsync(string movieDirectory)
        {
            if (!_movieScoutOptions.FetchTechnicalInfo)
            {
                return;
            }

            try
            {
                FileInfo? primary = SelectPrimaryVideoFile(movieDirectory);
                StreamDetailsXML? cached = LoadCachedStreamDetails(movieDirectory);

                if (primary == null)
                {
                    // Nothing to probe this run (file temporarily missing/moved out of the folder) -
                    // carry forward whatever was already cached rather than letting SaveMeta silently
                    // overwrite mymovies.xml/movie.nfo with a null StreamDetails.
                    _movieXML.StreamDetails = cached;
                    return;
                }

                if (!FFmpegProvisioningHelper.IsProvisioned())
                {
                    Log("Downloading FFmpeg (one-time setup)", MediaScoutMessage.MessageType.Task);
                }

                Log("Reading Technical Info for \"" + primary.Name + "\"", MediaScoutMessage.MessageType.Task);

                bool isCacheHit = !_movieScoutOptions.ForceUpdate && cached != null && cached.SourceFileSizeBytes == primary.Length;
                _movieXML.StreamDetails = await VideoTechInfoHelper.ResolveAsync(primary.FullName, cached, _movieScoutOptions.ForceUpdate);
                _streamDetailsChanged = !isCacheHit;

                Log(isCacheHit ? "Using Cached Technical Info" : "Done", MediaScoutMessage.MessageType.TaskResult);
            }
            catch (Exception ex)
            {
                // A download/probe failure (no internet, corrupt file, etc.) should degrade to "no
                // technical info for this movie," not abort Process for the whole batch.
                Log("Unable to read technical info: " + ex.Message, MediaScoutMessage.MessageType.TaskWarning);
            }
        }

        private void SaveMeta(string directory)
        {
            try
            {
                bool forceUpdate = _movieScoutOptions.ForceUpdate == true;
                if (_movieScoutOptions.SaveXBMCMeta)
                {
                    string nfoPath = _movieXML.GetNFOFilePath(directory);
                    ScoutMetadataWriter.SaveIfNeeded<MovieNFO>(nfoPath, nfoPath, _movieXML.ID, nfo => nfo.ID, forceUpdate, _streamDetailsChanged, () => _movieXML.SaveNFO(directory), Log);
                }

                if (_movieScoutOptions.SaveMyMoviesMeta)
                {
                    string xmlPath = _movieXML.GetXMLFilePath(directory);
                    ScoutMetadataWriter.SaveIfNeeded<MovieXML>(xmlPath, xmlPath, _movieXML.ID, xml => xml.ID, forceUpdate, _streamDetailsChanged, () => _movieXML.SaveXML(directory), Log);
                }
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
            }
        }

        // Keyed by TMDB person ID, scoped to one ProcessMovieDirectory call. The same person can be
        // resolved from two different loops below (XBMC actors + ImagesByName actors) when both
        // output formats are enabled; without this, that's two GetPersonImagesAsync round-trips for
        // what is the same URL both times. PersonXML.Thumb is [XmlIgnore] - purely an in-memory
        // "where to download from" value for this run, never persisted - so memoizing it here has
        // no effect on what ends up in the movie's saved NFO/XML.
        private readonly Dictionary<string, string> _personThumbUrlMemo = [];

        private async Task EnsurePersonThumbResolvedAsync(PersonXML personXML, CancellationToken cancellationToken)
        {
            if (!String.IsNullOrEmpty(personXML.ID) && _personThumbUrlMemo.TryGetValue(personXML.ID, out string? memoizedThumb))
            {
                personXML.Thumb = memoizedThumb;
                return;
            }

            await UpdatePersonThumbAsync(personXML, cancellationToken);

            if (!String.IsNullOrEmpty(personXML.ID) && !String.IsNullOrEmpty(personXML.Thumb))
            {
                _personThumbUrlMemo[personXML.ID] = personXML.Thumb;
            }
        }

        private async Task UpdatePersonThumbAsync(PersonXML personXML, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(personXML.ID) || !int.TryParse(personXML.ID, out int personId))
            {
                return;
            }

            PosterXML? firstImage = (await _tmdbService.GetPersonImagesAsync(personId, cancellationToken)).ToPersonImageList()?.FirstOrDefault();
            if (firstImage != null)
            {
                personXML.Thumb = firstImage.PosterUri;
            }
        }

        private async Task SaveImage(string directory, string fileName, PosterXML[]? posterArray, int index, MoviePosterType moviePosterType, AsyncOperation? thread = null)
        {
            string kind = moviePosterType.ToString().Replace("_", " ");
            Log("Saving " + kind + " as " + fileName, MediaScoutMessage.MessageType.Task);

            string imagePath = Path.Combine(directory, fileName);
            if (File.Exists(imagePath) && _movieScoutOptions.ForceUpdate != true)
            {
                Log(kind + " already exists, skipping", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            try
            {
                CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
                if (posterArray == null)
                {
                    bool backdrop = moviePosterType is MoviePosterType.Backdrop or MoviePosterType.FileBackdrop;
                    posterArray = (await _tmdbService.GetMovieImagesAsync(int.Parse(_movieXML.ID!), cancellationToken)).ToPosterArray(backdrop, LanguageHelper.GetLanguageAbbreviation());
                }

                if (posterArray != null && index < posterArray.Length)
                {
                    await _imageDownloadHelper.DownloadToFileAsync(posterArray[index].PosterUri!, imagePath, cancellationToken);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                else
                {
                    Log("No " + kind + "s Found", MediaScoutMessage.MessageType.TaskWarning);
                }
            }
            catch (OperationCanceledException)
            {
                // An Abort or Skip the user asked for - let the operation engine report it, not log an error.
                throw;
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
            }
        }

        #endregion

        [GeneratedRegex(".cd([0-9]+)", RegexOptions.IgnoreCase)]
        private static partial Regex DiscNumberDotRegex();

        [GeneratedRegex("cd([0-9]+)", RegexOptions.IgnoreCase)]
        private static partial Regex DiscNumberRegex();
    }
}
