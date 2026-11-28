using System;
using System.Collections.Generic;
using System.Globalization;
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
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Enums;
using MediaScout.Extensions;
using MediaScout.Helpers;
using MediaScout.MetadataMapping;
using MediaScout.Models;
using MediaScout.Models.NFO;
using MediaScout.Models.XML;

namespace MediaScout.Scouts
{
    public class TVScout
    {
        private readonly MediaScoutMessage.Message _message;

        // The options in force: the global ones, or those overlaid with a title's own naming overrides while it is processed.
        private TVScoutOptions _tvScoutOptions;
        private readonly ITVDBMetadataService _tvdbService;
        private readonly ITMDBMetadataService _tmdbService;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;
        private readonly string _imagesByNameLocation;

        private PosterXML[]? _posterArray;
        private PosterXML[]? _backdropArray;
        private PosterXML[]? _bannerArray;

        // Set at the top of ProcessDirectory/ProcessSeasonDirectory/ProcessSeason/ProcessEpisode/
        // ProcessFile as processing descends show -> season -> episode/file, and read automatically
        // by Log(...). Safe as a mutable field because a single TVScout instance is reused strictly
        // sequentially across a whole batch (see the _posterArray/_backdropArray/_bannerArray reset
        // comment in ProcessDirectory below), never concurrently.
        private TranscriptContext _context = TranscriptContext.None;

        private TVShowXML _tvShowXML = null!;

        // Set once a live, cache-bypassing series refetch has been forced for the show currently
        // being processed, so a run of several invalid episode files in a row (e.g. stub/junk files
        // numbered past the show's real episode count) triggers that refetch only once instead of
        // once per file. Reset per show alongside the scratch arrays below.
        private bool _hasForcedSeriesRefresh;

        // The version labels of the episode files of the season being processed (see ProcessSeason), by file path; null outside a season run.
        private Dictionary<string, string>? _episodeVersionLabels;

        // True when this run's tvshow.nfo belonged to a different match (the show was re-matched), so
        // each season.nfo written below must be replaced too. Set in SaveMeta, which runs before any
        // season is processed; reset there on every run because TVScout instances are reused across shows.
        private bool _showMatchChanged;

        public TVScout(TVScoutOptions tvScoutOptions, MediaScoutMessage.Message message, string imagesByNameLocation, ITVDBMetadataService tvdbService, ITMDBMetadataService tmdbService, IOpenSubtitlesMetadataService openSubtitlesService, ImageDownloadHelper imageDownloadHelper, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            (_tvScoutOptions, _baseOptions, _message, _imagesByNameLocation) = (tvScoutOptions, tvScoutOptions, message, imagesByNameLocation);

            _tvdbService = tvdbService;
            _tmdbService = tmdbService;
            _openSubtitlesService = openSubtitlesService;
            _imageDownloadHelper = imageDownloadHelper;
            _subtitleDownloadHelper = subtitleDownloadHelper;
        }

        public TVShowXML TVShowXML
        {
            get => _tvShowXML;
            set => _tvShowXML = value;
        }

        // Captured by ProcessEpisode so callers can learn where a loose/unsorted episode
        // actually landed on disk without re-deriving show/season-folder naming logic.
        public string? LastProcessedShowDirectory { get; private set; }
        public string? LastProcessedEpisodeDirectory { get; private set; }

        private void Log(string text, MediaScoutMessage.MessageType type) => _message(text, type, _context);

        // The factory-snapshotted global options; _tvScoutOptions is this (or a per-title overlay of it).
        private readonly TVScoutOptions _baseOptions;

        // Re-resolves _tvScoutOptions for the show in showDirectory on every entry point, because one
        // TVScout instance is reused across shows - without resetting to the base options, a previous
        // show's overrides would leak into the next. Overrides apply only while the title is still
        // matched to the series ID they were authored for; otherwise global formats are used and the
        // sidecar is left untouched (a log line, never a prompt, so batch runs stay silent).
        private void ApplyTitleOverrides(string showDirectory, bool logIgnored = false)
        {
            _tvScoutOptions = _baseOptions;

            TitleOverrides? overrides = TitleOverridesStore.Load(showDirectory);
            switch (TitleOverridesStore.Evaluate(overrides, _tvShowXML?.ID))
            {
                case TitleOverridesStore.Status.Active:
                    _tvScoutOptions = _baseOptions.WithOverrides(overrides!);
                    break;
                case TitleOverridesStore.Status.InactiveDifferentMatch when logIgnored:
                    Log(String.Format("Naming overrides ignored: they were saved for a different match ({0}).", overrides!.TitleAtSave ?? overrides.MatchedId), MediaScoutMessage.MessageType.Task);
                    break;
            }
        }

        #region Process TVShow Directory

        public async Task<string> ProcessDirectory(string directory, AsyncOperation? thread = null, Action<string>? onMetadataSaved = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            _context = new TranscriptContext(TranscriptMediaType.TVShow, _tvShowXML.SeriesName ?? _tvShowXML.Title, FolderPath: directory);
            ApplyTitleOverrides(directory, logIgnored: true);

            // Reset the scratch arrays before each show - a single TVScout instance is reused
            // across multiple shows when batch-processing (e.g. "Process All"/multi-select), so
            // without resetting here a "download all variants" flag would leak the previous show's
            // array into every later show instead of refetching per show.
            _posterArray = null;
            _backdropArray = null;
            _bannerArray = null;
            _hasForcedSeriesRefresh = false;

            (directory, string directoryName, bool directoryRenamed) = RenameShowDirectory(directory);

            // The directory name is derived from the show's title, so a rename here means this is
            // a genuine re-match to a different show, not just a routine reprocess of an unchanged
            // one - any existing folder-level art was downloaded for the *previous* match and is
            // now wrong. Clear it so the series poster/backdrop/banner steps below (which
            // otherwise skip re-downloading a file that already exists) fetch fresh, correct art.
            if (directoryRenamed)
            {
                DeleteStaleArtworkImages(directory, _tvScoutOptions.GetSeriesPosters);
            }

            SaveMeta(directory);

            // Series-level metadata (title, genres, cast list, etc.) is now on disk and the
            // directory rename (if any) is already resolved - let the caller refresh the UI-bound
            // TVShow's Detail panel now instead of waiting for every season/episode and every
            // poster/backdrop/banner/actor/crew image below to finish downloading too.
            onMetadataSaved?.Invoke(directoryName);

            await SaveArtworkAsync(
                directory, -1, _tvScoutOptions.GetSeriesPosters,
                _tvScoutOptions.DownloadAllTVPosters, _tvScoutOptions.DownloadAllTVBackdrops, _tvScoutOptions.DownloadAllTVBanners,
                (TVShowPosterType.Poster, TVShowPosterType.Backdrop, TVShowPosterType.Banner),
                ("Downloading All Posters", "Download All Backdrops", "Downloading All Banners "),
                thread, cancellationToken);
            await SavePersonThumbsAsync(directory, thread);
            await SortLooseEpisodesAsync(directory, thread);
            await ProcessLooseEpisodesInPlaceAsync(directory, thread);
            await ProcessSeasonFoldersAsync(directory, thread);

            return directoryName;
        }

        // Renames the show's folder to match its title, when asked to. Returns the folder's path from now on, the name to report
        // for it ("d:" in front when it was merged into a folder that already existed), and whether it was renamed.
        private (string Directory, string DisplayName, bool Renamed) RenameShowDirectory(string directory)
        {
            string name = FileSystemHelper.GetDirectoryName(directory);
            if (!_tvScoutOptions.RenameFiles)
            {
                return (directory, name, false);
            }

            string newName = GetTVFolderName();
            if (newName == name)
            {
                return (directory, name, false);
            }

            string newDirectory = Path.Combine(Path.GetDirectoryName(directory)!, newName);
            bool merged = FileSystemHelper.MergeDirectories(directory, newDirectory, _tvScoutOptions.OverWriteFiles);
            _context = _context with { FolderPath = newDirectory };
            return (newDirectory, merged ? $"d:{newName}" : newName, true);
        }

        // The artwork of a show (seasonNumber -1) or of one of its seasons. folder.jpg, fanart.jpg and banner.jpg are saved
        // whenever the main images are wanted, and the numbered variants only when all of them were asked for. The messages are
        // the ones that announce each "all of them" download.
        private async Task SaveArtworkAsync(
            string directory, int seasonNumber, bool getMainImages, bool downloadAllPosters, bool downloadAllBackdrops, bool downloadAllBanners,
            (TVShowPosterType Poster, TVShowPosterType Backdrop, TVShowPosterType Banner) types,
            (string Posters, string Backdrops, string Banners) startMessages,
            AsyncOperation? thread, CancellationToken cancellationToken)
        {
            if (getMainImages)
            {
                await SaveImage(directory, "folder.jpg", _posterArray, 0, seasonNumber, types.Poster, thread);
            }

            if (downloadAllPosters)
            {
                await DownloadAllImagesAsync(directory, seasonNumber, startMessages.Posters, "No Posters Found", types.Poster, i => [$"folder{i}.jpg"], thread, cancellationToken);
            }

            if (getMainImages)
            {
                // fanart.jpg is the generic backdrop filename - saved unconditionally alongside
                // folder.jpg regardless of metadata format, same as the poster. backdrop.jpg is an
                // additional MyMovies-specific copy, only written when that format is enabled.
                await SaveImage(directory, "fanart.jpg", _backdropArray, 0, seasonNumber, types.Backdrop, thread);

                if (_tvScoutOptions.SaveMyMoviesMeta)
                {
                    await SaveImage(directory, "backdrop.jpg", _backdropArray, 0, seasonNumber, types.Backdrop, thread);
                }
            }

            if (downloadAllBackdrops)
            {
                await DownloadAllImagesAsync(directory, seasonNumber, startMessages.Backdrops, "No Backdrops Found", types.Backdrop, BackdropFileNames, thread, cancellationToken);
            }

            if (getMainImages)
            {
                await SaveImage(directory, "banner.jpg", _bannerArray, 0, seasonNumber, types.Banner, thread);
            }

            if (downloadAllBanners)
            {
                await DownloadAllImagesAsync(directory, seasonNumber, startMessages.Banners, "No Banners Found", types.Banner, i => [$"banner{i}.jpg"], thread, cancellationToken);
            }
        }

        // The numbered backdrop files saved for the formats that are switched on.
        private IEnumerable<string> BackdropFileNames(int index)
        {
            if (_tvScoutOptions.SaveXBMCMeta)
            {
                yield return $"fanart{index}.jpg";
            }

            if (_tvScoutOptions.SaveMyMoviesMeta)
            {
                yield return $"backdrop{index}.jpg";
            }
        }

        // Saves every poster, backdrop or banner the metadata service has for the show or season, fetching the list the first time.
        private async Task DownloadAllImagesAsync(string directory, int seasonNumber, string startMessage, string noneFoundMessage, TVShowPosterType imageType, Func<int, IEnumerable<string>> fileNamesFor, AsyncOperation? thread, CancellationToken cancellationToken)
        {
            Log(startMessage, MediaScoutMessage.MessageType.Task);

            PosterXML[]? images = ImageArrayFor(imageType);
            if (images == null)
            {
                images = seasonNumber < 0
                    ? await GetSeriesPosterArrayAsync(imageType, cancellationToken)
                    : await GetSeasonPosterArrayAsync(seasonNumber, imageType, cancellationToken);
                SetImageArrayFor(imageType, images);
            }

            if (images == null || images.Length == 0)
            {
                Log(noneFoundMessage, MediaScoutMessage.MessageType.TaskWarning);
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
                    await SaveImage(directory, fileName, images, i, seasonNumber, imageType, thread);
                }
            }
        }

        // The fetched lists are kept per kind of picture, and shared by the show's and its seasons' pictures of that kind.
        private PosterXML[]? ImageArrayFor(TVShowPosterType imageType) => imageType switch
        {
            TVShowPosterType.Poster or TVShowPosterType.SeasonPoster => _posterArray,
            TVShowPosterType.Backdrop or TVShowPosterType.SeasonBackdrop => _backdropArray,
            _ => _bannerArray,
        };

        private void SetImageArrayFor(TVShowPosterType imageType, PosterXML[]? images)
        {
            switch (imageType)
            {
                case TVShowPosterType.Poster:
                case TVShowPosterType.SeasonPoster:
                    _posterArray = images;
                    break;
                case TVShowPosterType.Backdrop:
                case TVShowPosterType.SeasonBackdrop:
                    _backdropArray = images;
                    break;
                default:
                    _bannerArray = images;
                    break;
            }
        }

        // Saves the cast's and crew's thumbnails where the enabled formats expect them: a hidden ".actors" folder in the show's
        // folder for XBMC, and the shared ImagesByName folder for MyMovies.
        private async Task SavePersonThumbsAsync(string directory, AsyncOperation? thread)
        {
            if (!_tvScoutOptions.SaveTVActors && !_tvScoutOptions.SaveTVCrew)
            {
                return;
            }

            string personTypesLabel = ListHelper.BuildPersonTypesLabel(_tvScoutOptions.SaveTVActors, _tvScoutOptions.SaveTVCrew);

            if (_tvScoutOptions.SaveXBMCMeta)
            {
                string xbmcDirectory = new PersonXML().GetXBMCDirectory();
                Log(String.Format("Saving {0} Thumb in {1}", personTypesLabel, xbmcDirectory), MediaScoutMessage.MessageType.Task);
                if (_tvShowXML.Persons.Count != 0)
                {
                    string actorsDirectory = Path.Combine(directory, xbmcDirectory);
                    FileSystemHelper.CreateHiddenFolderIfMissing(actorsDirectory);

                    await SavePersonThumbListAsync("Saving Thumb Image for {0} ({1})", person => Path.Combine(actorsDirectory, person.GetXBMCFileName()), thread);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                else
                {
                    Log(String.Format("No {0} Found", personTypesLabel), MediaScoutMessage.MessageType.TaskWarning);
                }
            }

            if (_tvScoutOptions.SaveMyMoviesMeta && _tvScoutOptions.ImagesByNameEnabled)
            {
                Log(String.Format("Saving {0} Thumb in ImagesByName", personTypesLabel), MediaScoutMessage.MessageType.Task);
                if (!Directory.Exists(_imagesByNameLocation))
                {
                    Log("ImagesByName Location Not Defined", MediaScoutMessage.MessageType.TaskError);
                }
                else if (_tvShowXML.Persons.Count != 0)
                {
                    await SavePersonThumbListAsync("Saving Thumb of {0} ({1})", person => Path.Combine(_imagesByNameLocation, person.GetMyMoviesDirectory(), person.GetMyMoviesFileName()), thread);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                else
                {
                    Log(String.Format("No {0} Found", personTypesLabel), MediaScoutMessage.MessageType.TaskWarning);
                }
            }
        }

        // One thumbnail per wanted person (cast and guests, or crew, as the options say), downloaded unless it is already there and
        // an update was not asked for. A person with no picture on offer is skipped.
        private async Task SavePersonThumbListAsync(string logFormat, Func<PersonXML, string> thumbPathFor, AsyncOperation? thread)
        {
            foreach (PersonXML personXML in ListHelper.DistinctByPerson(_tvShowXML.Persons))
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                bool isCrew = personXML.Type == "Crew";
                bool isCastOrGuest = personXML.Type == "Actor" || personXML.Type == "Guest";
                if ((!isCrew && !isCastOrGuest) || (isCrew ? !_tvScoutOptions.SaveTVCrew : !_tvScoutOptions.SaveTVActors))
                {
                    continue;
                }

                Log(String.Format(logFormat, personXML.Name, isCrew ? "Crew" : "Cast"), MediaScoutMessage.MessageType.Task);

                if (!String.IsNullOrEmpty(personXML.Thumb))
                {
                    string thumbPath = thumbPathFor(personXML);
                    if (!File.Exists(thumbPath) || _tvScoutOptions.ForceUpdate)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(thumbPath)!);
                        await _imageDownloadHelper.DownloadToFileAsync(personXML.Thumb, thumbPath, thread?.Cts.Token ?? default);
                    }
                }

                Log("Done", MediaScoutMessage.MessageType.TaskResult);
            }
        }

        // Episodes sitting loose in the show's folder are moved into the season folder they belong to.
        private async Task SortLooseEpisodesAsync(string directory, AsyncOperation? thread)
        {
            if (_tvScoutOptions.MoveTVFiles != true)
            {
                return;
            }

            Log("Sorting Loose Episodes", MediaScoutMessage.MessageType.Task);

            IEnumerable<FileInfo> looseFiles = new DirectoryInfo(directory).GetFiles()
                .OrderBy(file => file.Name, Comparer<string>.Create(FileSystemHelper.NaturalCompare))
                .Where(file => AllowedFileTypes.Contains(_tvScoutOptions.AllowedFileTypes, file.Extension));
            foreach (FileInfo fileInfo in looseFiles)
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                await MoveFileToAppropriateFolder(directory, fileInfo, -1, -1, thread);
            }
        }

        // With Move TV Files off, episodes that sit directly in the show's folder (a layout Kodi and Emby allow) are processed where
        // they are: named and given their metadata, not moved into season folders.
        private async Task ProcessLooseEpisodesInPlaceAsync(string directory, AsyncOperation? thread)
        {
            if (_tvScoutOptions.MoveTVFiles)
            {
                return;
            }

            List<FileInfo> looseFiles = [.. new DirectoryInfo(directory).GetFiles()
                .OrderBy(file => file.Name, Comparer<string>.Create(FileSystemHelper.NaturalCompare))
                .Where(file => AllowedFileTypes.Contains(_tvScoutOptions.AllowedFileTypes, file.Extension))];
            foreach (FileInfo fileInfo in looseFiles)
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                await ProcessEpisode(directory, fileInfo, -1, true, thread);
            }
        }

        private async Task ProcessSeasonFoldersAsync(string directory, AsyncOperation? thread)
        {
            string xbmcActorsDirectoryName = new PersonXML().GetXBMCDirectory();
            foreach (DirectoryInfo seasonDirectory in new DirectoryInfo(directory).GetDirectories().OrderBy(d => d.Name, Comparer<string>.Create(FileSystemHelper.NaturalCompare)))
            {
                if (await thread.StopRequestedAsync())
                {
                    break;
                }

                // MediaScout itself creates this hidden folder for the cast and crew thumbs - it is not a season folder and its
                // presence is expected, so it is skipped silently rather than logging a "not a season folder" warning on every scan.
                if (seasonDirectory.Name == xbmcActorsDirectoryName)
                {
                    continue;
                }

                await ProcessSeasonDirectory(directory, seasonDirectory, thread);
            }
        }

        #endregion

        #region Process Season

        public async Task<string> ProcessSeasonDirectory(string showDirectory, DirectoryInfo seasonDirectoryInfo, AsyncOperation? thread = null)
        {
            ApplyTitleOverrides(showDirectory);
            string name = seasonDirectoryInfo.Name;

            (bool isSpecials, int? matchedSeasonNumber) = RecognizeSeasonFolder(name);
            if (!isSpecials && matchedSeasonNumber == null)
            {
                Log("Skipped \"" + name + "\" - not a season folder", MediaScoutMessage.MessageType.Warning);
                return name;
            }

            Log("Processing \"" + name + "\"", MediaScoutMessage.MessageType.Task);

            int seasonNumber = isSpecials ? 0 : matchedSeasonNumber!.Value;
            _context = _context with { Season = seasonNumber, SeasonTitle = name, FolderPath = seasonDirectoryInfo.FullName };

            // Make sure the discovered season number is valid (in the metadata from the metadata service)
            if (!_tvShowXML.Seasons.ContainsKey(seasonNumber))
            {
                Log("Invalid Season folder: \"" + name + "\"", MediaScoutMessage.MessageType.TaskError);
                return name;
            }

            string newName = isSpecials ? GetSpecialFolderName() : GetSeasonFolderName(seasonNumber);
            bool directoryRenamed = _tvScoutOptions.RenameFiles && name != newName;
            if (directoryRenamed)
            {
                bool merged = FileSystemHelper.MergeDirectories(seasonDirectoryInfo.FullName, Path.Combine(showDirectory, newName), _tvScoutOptions.OverWriteFiles);
                name = merged ? "d:" + newName : newName;
            }

            await ProcessSeason(showDirectory, newName, seasonNumber, directoryRenamed, thread);
            return name;
        }

        // Works out whether a folder is the Specials folder or a numbered season. Primary detection is a pipe-separated list of
        // literal keywords (e.g. "Season|Seasons"), each Regex.Escape'd so a user's text can never be interpreted as regex syntax,
        // wrapped in a non-capturing group so the appended digit-capture group participates the same way whichever alternative
        // matched. Failing that, a folder already renamed under a customized Season/Special Format that no longer overlaps with
        // the keyword list is still recognized by exact-matching what that format would currently produce for each known season.
        private (bool IsSpecials, int? SeasonNumber) RecognizeSeasonFolder(string folderName)
        {
            string seasonAlternation = string.Join("|", FileSystemHelper.SplitKeywordList(_tvScoutOptions.SeasonFolderName ?? string.Empty).Select(Regex.Escape));
            Match numbered = new Regex($"(?:{seasonAlternation}).{{0,1}}([0-9]+)", RegexOptions.IgnoreCase).Match(folderName);
            int? seasonNumber = numbered.Success ? int.Parse(numbered.Groups[1].Captures[0].Value) : null;

            string[] specialsKeywords = FileSystemHelper.SplitKeywordList(_tvScoutOptions.SpecialsFolderName ?? string.Empty);
            bool isSpecials = specialsKeywords.Any(keyword => string.Equals(folderName, keyword, StringComparison.OrdinalIgnoreCase));
            if (isSpecials || seasonNumber != null)
            {
                return (isSpecials, seasonNumber);
            }

            if (folderName == GetSpecialFolderName())
            {
                return (true, null);
            }

            int? byFormat = _tvShowXML.Seasons.Keys.Where(number => number != 0).Select(number => (int?)number).FirstOrDefault(number => folderName == GetSeasonFolderName(number!.Value));
            if (byFormat != null)
            {
                return (false, byFormat);
            }

            // Last, a Specials folder named under an earlier Special Format ("Green Wing - Specials" after the format became
            // "{0} ({2}) - Specials"): a Specials keyword as a word of its own, so Process renames it to the current format.
            return (FileSystemHelper.HasSpecialsKeyword(folderName, _tvScoutOptions.SpecialsFolderName), null);
        }

        public async Task ProcessSeason(string directory, string seasonName, int seasonNum, bool directoryRenamed, AsyncOperation? thread = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            _context = _context with { Season = seasonNum, SeasonTitle = seasonName };

            Log("Valid", MediaScoutMessage.MessageType.TaskResult);

            string seasonDirectory = Path.Combine(directory, seasonName);
            _context = _context with { FolderPath = seasonDirectory };

            // Reset the scratch arrays before each season - they're shared with the series-level
            // artwork and, when a "download all variants" flag is on, get cached onto this
            // instance for reuse within a single season. Without resetting here, processing
            // multiple seasons through one TVScout instance (e.g. "Process All Seasons") would
            // leak the first season's array into every later season instead of refetching per season.
            _posterArray = null;
            _backdropArray = null;
            _bannerArray = null;

            // A season folder rename usually just normalizes to the configured naming convention,
            // but it can also follow a genuine show re-match - either way, any art already sitting
            // here was downloaded before this rename, so clear it and let the steps below (which
            // otherwise skip a file that already exists) fetch fresh art under the new name.
            if (directoryRenamed)
            {
                DeleteStaleArtworkImages(seasonDirectory, _tvScoutOptions.GetSeasonPosters);
            }

            await SaveArtworkAsync(
                seasonDirectory, seasonNum, _tvScoutOptions.GetSeasonPosters,
                _tvScoutOptions.DownloadAllTVSeasonPosters, _tvScoutOptions.DownloadAllTVSeasonBackdrops, _tvScoutOptions.DownloadAllTVSeasonBanners,
                (TVShowPosterType.SeasonPoster, TVShowPosterType.SeasonBackdrop, TVShowPosterType.SeasonBanner),
                (String.Format("Downloading All {0} Poster", _tvScoutOptions.SeasonFolderName), String.Format("Downloading All {0} Backdrops", seasonName), String.Format("Downloading All {0} Banners", seasonName)),
                thread, cancellationToken);

            SaveSeasonMeta(seasonDirectory, seasonNum);

            List<FileInfo> episodeFiles = [.. new DirectoryInfo(seasonDirectory).GetFiles()
                .OrderBy(file => file.Name, Comparer<string>.Create(FileSystemHelper.NaturalCompare))
                .Where(file => AllowedFileTypes.Contains(_tvScoutOptions.AllowedFileTypes, file.Extension))];

            // Two files for one episode that differ by a " - label" are versions of it (Jellyfin and Emby). Their labels are worked out
            // now, before any of them is renamed, because renaming one changes what it shares with the other.
            _episodeVersionLabels = [];
            foreach (FileInfo episodeFile in episodeFiles)
            {
                if (VersionLabels.ForEpisodeFile(episodeFile, _tvScoutOptions.AllowedFileTypes, allowDifferingTails: true) is { } label)
                {
                    _episodeVersionLabels[episodeFile.FullName] = label;
                }
            }

            try
            {
                foreach (FileInfo fileInfo in episodeFiles)
                {
                    if (await thread.StopRequestedAsync())
                    {
                        break;
                    }

                    await ProcessEpisode(directory, fileInfo, seasonNum, true, thread);
                }
            }
            finally
            {
                _episodeVersionLabels = null;
            }
        }

        #endregion

        #region Process Episode Routines

        public async Task<string?> ProcessEpisode(string showDirectory, FileInfo fileInfo, int seasonNumber, bool isInsideShowDir, AsyncOperation? thread = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            ApplyTitleOverrides(showDirectory);
            _context = _context with { Season = seasonNumber, FolderPath = fileInfo.DirectoryName, FileName = fileInfo.Name };

            // A trailer, sample or other extra named by suffix ("... S01E01-featurette.mkv") is not an episode: left exactly as it is,
            // or it would be renamed to the episode it sits beside and take its place.
            if (ExtraFileNames.IsEpisodeExtra(fileInfo.Name))
            {
                Log(String.Format("Skipped \"{0}\" - an extra, not an episode", fileInfo.Name), MediaScoutMessage.MessageType.Task);
                return null;
            }

            if (_tvScoutOptions.MoveTVFiles && !isInsideShowDir)
            {
                (showDirectory, fileInfo) = MoveIntoShowDirectory(showDirectory, fileInfo);
            }

            LastProcessedShowDirectory = showDirectory;

            Log(String.Format("Processing File: \"{0}\"", fileInfo.Name), MediaScoutMessage.MessageType.Task);

            try
            {
                // An episode marked only "E05" takes the season of the season folder it is in (not of the show folder itself).
                bool inSeasonFolder = !string.Equals(
                    Path.GetFullPath(fileInfo.DirectoryName!).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(showDirectory).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
                (int Season, int Episode)? resolved = await ResolveEpisodeAsync(fileInfo, inSeasonFolder ? seasonNumber : -1, cancellationToken);
                if (resolved == null)
                {
                    return null;
                }

                (int seasonID, int episodeID) = resolved.Value;

                Log(String.Format("Season: {0}, Episode: {1}", seasonID, episodeID), MediaScoutMessage.MessageType.TaskResult);

                // Do we know what season this file "thinks" it belongs to, and is it in the right folder?
                if (seasonID != seasonNumber && _tvScoutOptions.MoveTVFiles)
                {
                    fileInfo = await MoveFileToAppropriateFolder(showDirectory, fileInfo, seasonID, episodeID, thread);
                }

                if (!EpisodeIsKnown(seasonID, episodeID, out _))
                {
                    Log(String.Format("Episode {0} not found in Season {1}", episodeID, seasonID), MediaScoutMessage.MessageType.Warning);

                    // The episode wasn't found - the show's data may have changed since it was loaded or cached, so refetch
                    // once per show and look again.
                    await RefreshSeriesOnceAsync(cancellationToken);
                    if (!EpisodeIsKnown(seasonID, episodeID, out _))
                    {
                        Log("Invalid Episode, Skipping", MediaScoutMessage.MessageType.Warning);
                        return null;
                    }
                }

                LastProcessedEpisodeDirectory = fileInfo.DirectoryName;
                return await ProcessFile(showDirectory, fileInfo, seasonID, episodeID, thread, EpisodesInFile(fileInfo.Name, seasonID, episodeID));
            }
            catch (OperationCanceledException)
            {
                // An Abort or Skip the user asked for - let the operation engine report it, not log an error.
                throw;
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.Error);
            }

            return null;
        }

        // Moves an episode that is outside the show's folder into it, keeping both when a different file of the same name is
        // already there ("Name #2.ext"). Returns the show's folder and the file as it is afterwards.
        private (string ShowDirectory, FileInfo File) MoveIntoShowDirectory(string showDirectory, FileInfo fileInfo)
        {
            string newShowDirectory = Path.Combine(showDirectory, GetTVFolderName());
            Directory.CreateDirectory(newShowDirectory);

            FileInfo oldFileInfo = new(fileInfo.FullName);
            string newFilePath = FileSystemHelper.GetFreeNumberedPath(Path.Combine(newShowDirectory, fileInfo.Name));

            FileInfo moved = MoveFile(fileInfo.FullName, newFilePath, false);
            if (moved.FullName == newFilePath)
            {
                MoveRelatedFiles(oldFileInfo, newShowDirectory);
            }

            _context = _context with { FolderPath = moved.DirectoryName, FileName = moved.Name };
            return (newShowDirectory, moved);
        }

        // Whether the show's metadata has that episode of that season.
        private bool EpisodeIsKnown(int seasonID, int episodeID, out SeasonXML? season) =>
            _tvShowXML.Seasons.TryGetValue(seasonID, out season) && season.Episodes.ContainsKey(episodeID);

        // The show's data may be stale (say, an on-disk cache written before a season existed), so it is refetched once per show,
        // bypassing the cache. Several unknown episodes in a row do not each pay for their own live refetch.
        private async Task RefreshSeriesOnceAsync(CancellationToken cancellationToken)
        {
            if (_hasForcedSeriesRefresh)
            {
                return;
            }

            Log("Refetching Series Data", MediaScoutMessage.MessageType.Task);
            await RefreshTvShowAsync(cancellationToken);
            _hasForcedSeriesRefresh = true;
        }

        // The season and episode a file is, from its name. An explicit season and episode ("S01E02", "1x02") wins. A name with none
        // but an air date ("Show 2011-11-15") is a daily show's episode, looked up by that date in the show's data. In a season folder
        // (folderSeason 0 or more), an episode marked only "E05" or "ep05" takes the folder's season. Null when none of these works.
        private async Task<(int Season, int Episode)?> ResolveEpisodeAsync(FileInfo fileInfo, int folderSeason, CancellationToken cancellationToken)
        {
            if (!FileNameHelper.HasExplicitSeasonEpisode(fileInfo.Name)
                && FileNameHelper.TryParseAirDate(fileInfo.Name, out string airDate)
                && await FindEpisodeAiredOnAsync(airDate, cancellationToken) is { } byDate)
            {
                Log(String.Format("Aired {0}: Season {1}, Episode {2}", airDate, byDate.Season, byDate.Episode), MediaScoutMessage.MessageType.TaskResult);
                return byDate;
            }

            if (FileNameHelper.TryParseTVFileName(fileInfo.Name, out int seasonID, out int episodeID))
            {
                return (seasonID, episodeID);
            }

            if (folderSeason >= 0 && FileNameHelper.TryParseEpisodeOnly(fileInfo.Name, out int episodeOnly))
            {
                Log(String.Format("No season in the name; using the folder's season {0}", folderSeason), MediaScoutMessage.MessageType.TaskResult);
                return (folderSeason, episodeOnly);
            }

            LogUnreadableEpisodeNumbers(seasonID, episodeID);
            return null;
        }

        // The one episode that aired on a date; a regular episode is preferred over a special that aired the same day. The show's data
        // is refetched once when nothing aired that day, as it may be stale.
        private async Task<(int Season, int Episode)?> FindEpisodeAiredOnAsync(string airDate, CancellationToken cancellationToken)
        {
            List<(int Season, int Episode)> aired = EpisodesAiredOn(airDate);
            if (aired.Count == 0)
            {
                await RefreshSeriesOnceAsync(cancellationToken);
                aired = EpisodesAiredOn(airDate);
            }

            List<(int Season, int Episode)> regular = [.. aired.Where(e => e.Season != 0)];
            if (aired.Count == 1 || regular.Count == 1)
            {
                return aired.Count == 1 ? aired[0] : regular[0];
            }

            if (aired.Count > 1)
            {
                Log(String.Format("Several episodes aired on {0}; the file name does not say which", airDate), MediaScoutMessage.MessageType.Warning);
            }

            return null;
        }

        private List<(int Season, int Episode)> EpisodesAiredOn(string airDate) =>
            [.. _tvShowXML.Seasons.SelectMany(season => season.Value.Episodes
                .Where(episode => string.Equals(episode.Value.FirstAired?.Trim(), airDate, StringComparison.Ordinal))
                .Select(episode => (season.Key, episode.Key)))];

        private void LogUnreadableEpisodeNumbers(int seasonID, int episodeID)
        {
            static string Describe(int number) => number == -1 ? "Unable to extract" : number.ToString();
            Log(String.Format("Season: {0}, Episode: {1}", Describe(seasonID), Describe(episodeID)), MediaScoutMessage.MessageType.TaskError);
        }

        // The episodes a file holds: more than one for a multi-episode file ("S01E01-E02"), and only those the show's data knows
        // (a file that names an episode TVDB does not have keeps the ones it does).
        private IReadOnlyList<int> EpisodesInFile(string fileName, int seasonID, int episodeID)
        {
            IReadOnlyList<int> named = FileNameHelper.EpisodeNumbers(fileName, seasonID, episodeID);
            if (named.Count == 1)
            {
                return named;
            }

            List<int> known = [.. named.Where(number => EpisodeIsKnown(seasonID, number, out _))];
            if (known.Count < named.Count)
            {
                Log(String.Format("Episode(s) {0} not found in Season {1}", string.Join(", ", named.Except(known)), seasonID), MediaScoutMessage.MessageType.Warning);
            }

            Log(String.Format("Episodes: {0}", string.Join(", ", known)), MediaScoutMessage.MessageType.TaskResult);
            return known;
        }

        public async Task<string?> ProcessFile(string showDirectory, FileInfo fileInfo, int seasonID, int episodeID, AsyncOperation? thread = null, IReadOnlyList<int>? episodeNumbers = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            if (thread != null && thread.IsCurrentItemCancellationRequested) { return null; }

            EpisodeXML episodeXML = _tvShowXML.Seasons[seasonID].Episodes[episodeID];

            // A multi-episode file names and describes all its episodes; everything else (artwork, subtitles, technical details) is
            // the first one's, as it is one video.
            List<EpisodeXML> episodesInFile = [.. (episodeNumbers is { Count: > 1 } ? episodeNumbers : [episodeID]).Select(number => _tvShowXML.Seasons[seasonID].Episodes[number])];

            _context = _context with { Season = seasonID, Episode = episodeID, EpisodeTitle = episodeXML.EpisodeName, FolderPath = fileInfo.DirectoryName, FileName = fileInfo.Name };

            // Must run before both the rename below (naming placeholders need it) and saving the episode
            // metadata (persistence needs it). Unlike MovieScout, no file-type filter is needed first - TV has
            // no Trailer/Sample concept, so fileInfo IS definitionally this episode's one video file.
            bool streamDetailsChanged = await ResolveEpisodeStreamDetailsAsync(episodeXML, fileInfo);

            if (_tvScoutOptions.SaveMyMoviesMeta)
            {
                FileSystemHelper.CreateHiddenFolderIfMissing(episodeXML.GetMetadataFolder(fileInfo.DirectoryName!));
            }

            if (_tvScoutOptions.RenameFiles)
            {
                fileInfo = RenameEpisodeFile(fileInfo, episodesInFile, seasonID, episodeID);
            }

            if (_tvScoutOptions.GetEpisodePosters)
            {
                await SaveEpisodePosterAsync(episodeXML, fileInfo, thread);
            }

            foreach (EpisodeXML other in episodesInFile.Skip(1))
            {
                other.StreamDetails = episodeXML.StreamDetails;
            }

            SaveEpisodeMetadata(episodesInFile, fileInfo, streamDetailsChanged);

            // Not attempted in a build without an OpenSubtitles application key (one built from source).
            if (_tvScoutOptions.DownloadSubtitles && OpenSubtitlesAccess.Available)
            {
                try
                {
                    await DownloadSubtitlesAsync(episodeXML, fileInfo, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log("Unable to download subtitles: " + ex.Message, MediaScoutMessage.MessageType.TaskError);
                }
            }

            return fileInfo.Name;
        }

        // Renames an episode's video file to the name the naming format gives it, and moves the files that belong with it along.
        // Returns the file as it is afterwards.
        private FileInfo RenameEpisodeFile(FileInfo fileInfo, IReadOnlyList<EpisodeXML> episodesInFile, int seasonID, int episodeID)
        {
            EpisodeXML episodeXML = episodesInFile[0];
            // An episode split over several files ("... - pt1", "... - pt2") keeps its part token, or both parts would want the
            // same name and the players could no longer stack them.
            // A version label it already has (" - 4K") is kept too, so two cuts of one episode do not both become "Name" and "Name #2".
            string versionLabel = _episodeVersionLabels != null
                ? _episodeVersionLabels.GetValueOrDefault(fileInfo.FullName) ?? string.Empty
                : VersionLabels.ForEpisodeFile(fileInfo, _tvScoutOptions.AllowedFileTypes, allowDifferingTails: false) ?? string.Empty;
            (string format, object?[] args) = (_tvScoutOptions.TVFileNameFormat!, GetEpisodeNamingFormatArgs(episodeXML, seasonID, episodeID));
            if (episodesInFile.Count > 1)
            {
                // A multi-episode file is named with its range ("01x01-01x02", "S01E01-E02") and every episode's name.
                string lastNumber = episodesInFile[^1].EpisodeNumber!.PadLeft(_tvScoutOptions.EpisodeNumZeroPadding, '0');
                string names = string.Join(" + ", episodesInFile.Select(e => e.EpisodeName?.Trim()).Where(n => !string.IsNullOrEmpty(n)).Distinct());
                (format, args) = NamingFormatter.WithEpisodeRange(format, args, lastNumber, names);
            }

            string newName = NamingFormatter.FormatFileName(format, args, _tvScoutOptions.FileNameReplaceChar)
                + versionLabel
                + (SplitFileNames.FindSplitToken(fileInfo, _tvScoutOptions.AllowedFileTypes, episodeXML.EpisodeName) is { } partToken ? " - " + partToken : string.Empty);
            string newPath = Path.Combine(fileInfo.DirectoryName!, newName + fileInfo.Extension);

            // Nothing to do when the file already has that name, or is already a numbered duplicate of it ("Name #2.mkv").
            if (fileInfo.Name == newName + fileInfo.Extension
                || (File.Exists(newPath) && FileSystemHelper.IsNumberedDuplicateName(fileInfo.Name, newName, fileInfo.Extension)))
            {
                return fileInfo;
            }

            FileInfo oldFileInfo = new(fileInfo.FullName);

            // An episode's video file must never be silently deleted just because another file's computed name lands on the same
            // path - OverWriteFiles governs metadata/image overwrites elsewhere, but must never let one piece of media destroy
            // another. If the computed name is already taken by a different file, a "#2", "#3", ... suffix is used instead -
            // unconditionally, regardless of the OverWriteFiles setting.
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

        // The episode's picture: downloaded when the metadata has one, otherwise taken from the video itself. The XBMC-named thumb is
        // the generic per-episode image - saved unconditionally, same as folder.jpg/fanart.jpg at the show/season level. The
        // MyMovies-named copy is an additional write, only when that format is enabled.
        private async Task SaveEpisodePosterAsync(EpisodeXML episodeXML, FileInfo fileInfo, AsyncOperation? thread)
        {
            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            string xbmcThumbPath = episodeXML.GetXBMCThumbFilePath(fileInfo.DirectoryName!, baseName);

            if (!String.IsNullOrEmpty(episodeXML.PosterUrl))
            {
                try
                {
                    Task<bool> Download(string path)
                    {
                        return DownloadThenReportTrueAsync(episodeXML.PosterUrl, path, thread?.CurrentItemToken ?? default);
                    }

                    Log(String.Format("Saving Episode Poster as {0}", episodeXML.GetXBMCThumbFileName(baseName)), MediaScoutMessage.MessageType.Task);
                    await SaveIfMissingAsync(xbmcThumbPath, () => Download(xbmcThumbPath));

                    if (_tvScoutOptions.SaveMyMoviesMeta)
                    {
                        string myMoviesThumbPath = episodeXML.GetMyMoviesThumbFilePath(fileInfo.DirectoryName!);
                        Log(String.Format("Saving Episode Poster as {0}", episodeXML.GetMyMoviesThumbFileName()), MediaScoutMessage.MessageType.Task);
                        await SaveIfMissingAsync(myMoviesThumbPath, () => Download(myMoviesThumbPath));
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

                return;
            }

            // No picture in the metadata: the XBMC-named thumb is extracted from the video regardless of metadata format.
            Log("Saving thumbnail from video as " + episodeXML.GetXBMCThumbFileName(baseName), MediaScoutMessage.MessageType.Task);
            await SaveIfMissingAsync(xbmcThumbPath, () => ExtractThumbFromVideoAsync(fileInfo, xbmcThumbPath));

            if (_tvScoutOptions.SaveMyMoviesMeta)
            {
                string myMoviesThumbPath = episodeXML.GetMyMoviesThumbFilePath(fileInfo.DirectoryName!);
                Log(String.Format("Saving thumbnail from video as {0}", episodeXML.GetMyMoviesThumbFileName()), MediaScoutMessage.MessageType.Task);
                await SaveIfMissingAsync(myMoviesThumbPath, async () =>
                {
                    if (!await ExtractThumbFromVideoAsync(fileInfo, myMoviesThumbPath))
                    {
                        return false;
                    }

                    episodeXML.PosterName = episodeXML.GetMyMoviesThumbFileName();
                    return true;
                });
            }
        }

        private async Task<bool> DownloadThenReportTrueAsync(string url, string filePath, CancellationToken cancellationToken)
        {
            await _imageDownloadHelper.DownloadToFileAsync(url, filePath, cancellationToken);
            return true;
        }

        private static async Task<bool> ExtractThumbFromVideoAsync(FileInfo video, string thumbPath)
        {
            if (!await VideoFileHelper.SaveThumbAsync(video.FullName, thumbPath, 0.25))
            {
                return false;
            }

            ImageLoader.NotifyFileChanged(thumbPath);
            return true;
        }

        // Creates a file unless it is already there, and says which happened. A creator that returns false could not make it.
        private async Task SaveIfMissingAsync(string filePath, Func<Task<bool>> create)
        {
            if (File.Exists(filePath))
            {
                Log("Already Exists, skipping", MediaScoutMessage.MessageType.TaskResult);
            }
            else if (await create())
            {
                Log("Done", MediaScoutMessage.MessageType.TaskResult);
            }
            else
            {
                Log("Unable to extract a thumbnail from this file", MediaScoutMessage.MessageType.TaskError);
            }
        }

        // The episode's metadata in each format that is switched on.
        private void SaveEpisodeMetadata(IReadOnlyList<EpisodeXML> episodesInFile, FileInfo fileInfo, bool streamDetailsChanged)
        {
            EpisodeXML episodeXML = episodesInFile[0];
            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            string directory = fileInfo.DirectoryName!;
            bool forceUpdate = _tvScoutOptions.ForceUpdate == true;

            if (_tvScoutOptions.SaveXBMCMeta)
            {
                ScoutMetadataWriter.SaveIfNeeded<EpisodeNFO>(
                    episodeXML.GetNFOFileName(baseName), episodeXML.GetNFOFilePath(directory, baseName), episodeXML.ID, nfo => nfo.ID,
                    forceUpdate, streamDetailsChanged, () => episodesInFile.SaveNFO(directory, baseName), Log);
            }

            if (_tvScoutOptions.SaveMyMoviesMeta)
            {
                ScoutMetadataWriter.SaveIfNeeded<EpisodeXML>(
                    episodeXML.GetXMLFileName(baseName), episodeXML.GetXMLFilePath(directory, baseName), episodeXML.ID, xml => xml.ID,
                    forceUpdate, streamDetailsChanged, () => episodeXML.SaveXML(directory, baseName), Log);
            }
        }

        #region Download Subtitles

        // AutoSelectSubtitle mirrors AutoSelectMovieTitle's shape, but TVScout (unlike the ViewModel
        // layer that owns AutoSelectMovieTitle's manual fallback) has no dialog access at all - so
        // when it's off, the only correct behavior here is to skip rather than guess. Skipping is
        // also what naturally keeps this feature silent during Process All/Fetch All: there is
        // structurally no prompt this method could ever show.
        private async Task DownloadSubtitlesAsync(EpisodeXML episodeXML, FileInfo fileInfo, CancellationToken cancellationToken)
        {
            Log("Searching for Subtitles", MediaScoutMessage.MessageType.Task);

            if (string.IsNullOrEmpty(_tvShowXML.IMDBID))
            {
                Log("Show has no IMDb ID to search by, skipping", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            if (!int.TryParse(episodeXML.SeasonNumber, out int seasonNumber) || !int.TryParse(episodeXML.EpisodeNumber, out int episodeNumber))
            {
                Log("Episode has no season/episode number to search by, skipping", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            if (!_tvScoutOptions.AutoSelectSubtitle)
            {
                Log("Auto-selection is disabled, skipping automatic download", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            string[] languages = _tvScoutOptions.SubtitleLanguages is { Length: > 0 } ? _tvScoutOptions.SubtitleLanguages : ["en"];
            string? movieHash = await TryComputeMovieHashAsync(fileInfo.FullName);

            SubtitleSearchResponse response;
            try
            {
                response = await _openSubtitlesService.SearchSubtitlesAsync(SubtitleSearchQueryHelper.BuildForEpisode(_tvShowXML, seasonNumber, episodeNumber, movieHash, languages), cancellationToken);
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
            string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(fileInfo.DirectoryName!, _tvScoutOptions.SubtitleStorageLocation, _tvScoutOptions.CustomSubtitleFolder);
            double? localFrameRate = episodeXML.StreamDetails?.FrameRate;

            foreach (string languageCode in languages)
            {
                var languageCandidates = response.Data.Where(s => string.Equals(s.Attributes?.Language, languageCode, StringComparison.OrdinalIgnoreCase)).ToList();

                await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Full, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);

                if (_tvScoutOptions.DownloadForcedSubtitles)
                {
                    await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Forced, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);
                }

                if (_tvScoutOptions.DownloadSdhSubtitles)
                {
                    await DownloadSubtitleVariantAsync(languageCandidates, languageCode, SubtitleVariant.Sdh, baseName, sidecarDirectory, fileInfo.FullName, localFrameRate, cancellationToken);
                }
            }
        }

        // A locked/unreadable file shouldn't block the whole subtitle search - the query still works
        // via IMDB id + season/episode alone, just without the hash-match guarantee.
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
            Subtitle? best = SubtitleSelectionHelper.SelectBestMatch(languageCandidates, variant, _tvScoutOptions.SubtitleExcludeMachineTranslated, localFrameRate);
            if (best?.Attributes?.Files == null || best.Attributes.Files.Count == 0)
            {
                Log(String.Format("Searching for {0} Subtitle ({1})", variant, languageCode), MediaScoutMessage.MessageType.Task);
                Log("No matching result found for this language", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            await _subtitleDownloadHelper.DownloadCandidateAsync(
               best, languageCode, variant, baseName, sidecarDirectory, ownerVideoFullPath,
               _tvScoutOptions.AllowedSubtitles!, _tvScoutOptions.SubtitleStorageLocation, _tvScoutOptions.CustomSubtitleFolder, Log, cancellationToken);
        }

        #endregion

        // Reads the EXISTING on-disk episode .xml directly - episodeXML itself comes from
        // _tvShowXML.Seasons[...].Episodes[...] (freshly mapped from a live TVDB call, per the same
        // architecture MovieScout's fresh-per-run _movieXML follows), never merged with what's
        // already saved, so it can never be used as the "what's cached" source.
        private StreamDetailsXML? LoadCachedEpisodeStreamDetails(string xmlFilePath)
        {
            if (!File.Exists(xmlFilePath))
            {
                return null;
            }

            try
            {
                XmlSerializer serializer = new(typeof(EpisodeXML));
                using StreamReader reader = new(xmlFilePath);
                return (serializer.Deserialize(reader) as EpisodeXML)?.StreamDetails;
            }
            catch
            {
                return null;
            }
        }

        // Returns whether a genuine re-probe happened (vs. reusing a cached value) - callers OR this
        // into their own "should I re-save metadata" guard, since ExistingMatchDiffers has no way to
        // know streamdetails changed underneath it. Deliberately a return value, not a class field
        // like MovieScout's _streamDetailsChanged: a single TVScout instance is reused across every
        // episode in a show's run (see the comment atop ProcessDirectory), so a class field would leak
        // "this episode's data changed" into every subsequent episode processed by this instance.
        private async Task<bool> ResolveEpisodeStreamDetailsAsync(EpisodeXML episodeXML, FileInfo fileInfo)
        {
            if (!_tvScoutOptions.FetchTechnicalInfo)
            {
                return false;
            }

            try
            {
                string xmlFilePath = episodeXML.GetXMLFilePath(fileInfo.DirectoryName!, Path.GetFileNameWithoutExtension(fileInfo.Name));
                StreamDetailsXML? cached = LoadCachedEpisodeStreamDetails(xmlFilePath);

                if (!FFmpegProvisioningHelper.IsProvisioned())
                {
                    Log("Downloading FFmpeg (one-time setup)", MediaScoutMessage.MessageType.Task);
                }

                Log("Reading Technical Info for \"" + fileInfo.Name + "\"", MediaScoutMessage.MessageType.Task);

                bool isCacheHit = !_tvScoutOptions.ForceUpdate && cached != null && cached.SourceFileSizeBytes == fileInfo.Length;
                episodeXML.StreamDetails = await VideoTechInfoHelper.ResolveAsync(fileInfo.FullName, cached, _tvScoutOptions.ForceUpdate);

                Log(isCacheHit ? "Using Cached Technical Info" : "Done", MediaScoutMessage.MessageType.TaskResult);
                return !isCacheHit;
            }
            catch (Exception ex)
            {
                // A download/probe failure (no internet, corrupt file, etc.) should degrade to "no
                // technical info for this episode," not abort Process for the whole show/season.
                Log("Unable to read technical info: " + ex.Message, MediaScoutMessage.MessageType.TaskWarning);
                return false;
            }
        }

        // {0}=SeriesName, {1}=SeasonNumber, {2}=EpisodeName, {3}=EpisodeNumber (unchanged),
        // {4}=Resolution, {5}=VideoCodec, {6}=AspectRatio, {7}=AudioCodec, {8}=AudioChannels -
        // null-guarded via StreamDetailsDisplayHelper.SanitizeForNaming so an un-probed episode (or
        // FetchTechnicalInfo disabled) doesn't throw if a naming pattern references these. Duration
        // deliberately has no naming placeholder - nobody names a file by its runtime; it's kept as a
        // display-only value (GUITypes/Episode.cs's Duration property), matching the movie side.
        // {9}=FirstAiredYear - appended rather than inserted alongside SeriesName (as Movies does with
        // its Production Year at {1}) so existing users' saved TV naming patterns don't have their
        // {1}-{8} indices shifted out from under them.
        private object?[] GetEpisodeNamingFormatArgs(EpisodeXML episodeXML, int seasonID, int episodeID)
        {
            StreamDetailsXML? streamDetails = episodeXML.StreamDetails;
            return new object?[]
            {
                _tvShowXML.SeriesName,
                seasonID.ToString().PadLeft(_tvScoutOptions.SeasonNumZeroPadding, '0'),
                episodeXML.EpisodeName!.Trim(),
                episodeID.ToString().PadLeft(_tvScoutOptions.EpisodeNumZeroPadding, '0'),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetResolutionLabel(streamDetails.Height) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetVideoCodecDisplayName(streamDetails.VideoCodec) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAspectRatioLabel(streamDetails.AspectRatio) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAudioCodecDisplayName(streamDetails.AudioCodec) : null),
                StreamDetailsDisplayHelper.SanitizeForNaming(streamDetails != null ? StreamDetailsDisplayHelper.GetAudioChannelsLabel(streamDetails.AudioChannels) : null),
                GetFirstAiredYear()
            };
        }

        // Derived fresh from TVShowXML.FirstAired (yyyy-MM-dd) rather than TVShowXML.Year, which is a
        // separate TVDB-supplied field used only for search-result-year matching
        // (SearchResultRanker.cs) and can go stale relative to it. Shared by GetEpisodeNamingFormatArgs
        // (File Format's {9}) and GetSeriesNamingFormatArgs (Folder Format's {1}).
        private string? GetFirstAiredYear() =>
            !string.IsNullOrEmpty(_tvShowXML.FirstAired) && _tvShowXML.FirstAired.Length >= 4 ? _tvShowXML.FirstAired.Substring(0, 4) : null;

        // A deliberately smaller, independently-indexed set of variables than
        // GetEpisodeNamingFormatArgs' {0}-{9} - the show's own folder is named before any episode
        // exists, so episode-level tokens (season/episode number, episode name, technical info) have
        // no meaning here. {0}=SeriesName, {1}=FirstAiredYear, {2}={tvdb-ID} tag, {3}=[tvdbid-ID] tag.
        private object?[] GetSeriesNamingFormatArgs()
        {
            return new object?[]
            {
                _tvShowXML.SeriesName,
                GetFirstAiredYear(),
                ProviderIdTags.TagsFor("tvdb", _tvShowXML.ID).Curly,
                ProviderIdTags.TagsFor("tvdb", _tvShowXML.ID).Square
            };
        }

        private string GetTVFolderName() =>
            NamingFormatter.FormatFolderName(_tvScoutOptions.TVFolderNameFormat!, GetSeriesNamingFormatArgs(), _tvScoutOptions.FileNameReplaceChar);

        // Scans this season's already-loaded episode air dates for the earliest/latest year - no extra
        // API call needed, since GetSeriesEpisodesByIdAsync already populates EpisodeXML.FirstAired for
        // every episode in _tvShowXML.Seasons. TVDB's own SeasonExtended.Year field exists on the wire
        // but isn't mapped/used - deriving from episode dates is simpler and handles specials whose
        // episodes may span several real years.
        private (string? StartYear, string? EndYear) GetSeasonYearRange(int seasonNumber)
        {
            if (!_tvShowXML.Seasons.TryGetValue(seasonNumber, out SeasonXML? season))
            {
                return (null, null);
            }

            List<int> years = season.Episodes.Values
                .Select(e => e.FirstAired)
                .Where(a => !string.IsNullOrEmpty(a) && a.Length >= 4)
                .Select(a => int.Parse(a!.Substring(0, 4)))
                .ToList();

            return years.Count > 0 ? (years.Min().ToString(), years.Max().ToString()) : (null, null);
        }

        // {0}=SeriesName, {1}=SeasonNumber (zero-padded per SeasonFolderNumZeroPadding, independent of the
        // file name's SeasonNumZeroPadding), {2}=StartYear, {3}=EndYear, {4}=SeasonName. Shared by Season Format and Special Format -
        // Specials' episodes live under season number 0, so seasonNumber 0 doubles as "Specials" here.
        private object?[] GetSeasonNamingFormatArgs(int seasonNumber)
        {
            (string? startYear, string? endYear) = GetSeasonYearRange(seasonNumber);
            return new object?[]
            {
                _tvShowXML.SeriesName,
                seasonNumber.ToString().PadLeft(_tvScoutOptions.SeasonFolderNumZeroPadding, '0'),
                startYear,
                endYear,
                // Null for an unnamed season (TVDB's generic "Season N"), which formats as empty.
                _tvShowXML.Seasons.TryGetValue(seasonNumber, out SeasonXML? season) ? season.Name : null
            };
        }

        private string BuildSeasonFolderName(string format, int seasonNumber) =>
            NamingFormatter.FormatFolderName(format, GetSeasonNamingFormatArgs(seasonNumber), _tvScoutOptions.FileNameReplaceChar, isSeasonFolder: true);

        private string GetSeasonFolderName(int seasonNumber) => BuildSeasonFolderName(_tvScoutOptions.SeasonNameFormat!, seasonNumber);

        private string GetSpecialFolderName() => BuildSeasonFolderName(_tvScoutOptions.SpecialNameFormat!, 0);

        public async Task<FileInfo> MoveFileToAppropriateFolder(string showDirectory, FileInfo fileInfo, int seasonID, int episodeID, AsyncOperation? thread = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            Log(String.Format("File \"{0}\"", fileInfo.Name), MediaScoutMessage.MessageType.Task);

            // If either season id or episode id are not set then attempt to parse the file name for the values
            if (seasonID == -1 || episodeID == -1)
            {
                (seasonID, episodeID) = await ResolveEpisodeAsync(fileInfo, -1, cancellationToken) ?? (-1, -1);
            }

            if (seasonID == -1 || episodeID == -1)
            {
                return fileInfo;
            }

            _context = _context with { Season = seasonID, Episode = episodeID };

            Log(String.Format("Season: {0}, Episode: {1}", seasonID, episodeID), MediaScoutMessage.MessageType.TaskResult);

            // Make sure the discovered season/episode is valid (in the metadata from the metadata service). If not, it may just be
            // that the already-loaded show data is stale, so refetch once per show, bypassing the cache, before giving up.
            bool episodeKnown = EpisodeIsKnown(seasonID, episodeID, out SeasonXML? season);
            if (!episodeKnown)
            {
                await RefreshSeriesOnceAsync(cancellationToken);
                episodeKnown = EpisodeIsKnown(seasonID, episodeID, out season);
            }

            if (!episodeKnown)
            {
                Log(String.Format("Season {0} Not Found In {1}, Skipping", seasonID, _tvShowXML.Title), MediaScoutMessage.MessageType.Warning);
                return fileInfo;
            }

            string seasonFolderName = seasonID != 0 ? GetSeasonFolderName(seasonID) : GetSpecialFolderName();
            _context = _context with { SeasonTitle = seasonFolderName, EpisodeTitle = season!.Episodes[episodeID].EpisodeName };

            // Create the season folder if we have to
            string seasonFolderPath = Path.Combine(showDirectory, seasonFolderName);
            Directory.CreateDirectory(seasonFolderPath);

            string newPath = Path.Combine(seasonFolderPath, fileInfo.Name);
            if (fileInfo.FullName == newPath)
            {
                return fileInfo;
            }

            // Finally, move the file to its new place - under a numbered name if a different file is already there.
            FileInfo oldFileInfo = new(fileInfo.FullName);
            newPath = FileSystemHelper.GetFreeNumberedPath(newPath);
            fileInfo = MoveFile(fileInfo.FullName, newPath, false);
            if (fileInfo.FullName == newPath)
            {
                MoveRelatedFiles(oldFileInfo, seasonFolderPath);
            }

            _context = _context with { FolderPath = fileInfo.DirectoryName, FileName = fileInfo.Name };
            return fileInfo;
        }

        #endregion

        #region Move and Rename File Functions

        #region Move and Rename Related File Functions
        private void RenameRelatedFiles(FileInfo fi, String NewName)
        {
            RenameSubtitle(fi, NewName);
            RenameXBMCMeta(fi, NewName);
            RenameMyMoviesMeta(fi, NewName);
        }
        private void MoveRelatedFiles(FileInfo fi, String NewPath)
        {
            MoveSubtitle(fi, NewPath);
            MoveXBMCMeta(fi, NewPath);
            MoveMyMoviesMeta(fi, NewPath);
        }
        #endregion

        #region Move and Rename Subtitle Functions

        // Handles both the legacy flat sidecar ("Episode.srt") and language/flag-tagged downloaded
        // subtitles ("Episode.en.forced.srt") via SubtitleSidecarHelper, and resolves whichever
        // directory actually holds them (next to the video, or the shared CustomSubtitleFolder) rather
        // than assuming next-to-video.
        private void RenameSubtitle(FileInfo fileInfo, string newName)
        {
            string oldBaseName = Path.GetFileNameWithoutExtension(fileInfo.Name);
            string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(fileInfo.DirectoryName!, _tvScoutOptions.SubtitleStorageLocation, _tvScoutOptions.CustomSubtitleFolder);

            // Materialized before moving anything - MoveFile mutates sidecarDirectory, and continuing
            // to pull from a live Directory.EnumerateFiles walk while its own target directory changes
            // underneath it is undefined behavior.
            foreach (var (source, destinationFileName) in SubtitleSidecarHelper.ComputeRenamedSidecars(sidecarDirectory, oldBaseName, newName, _tvScoutOptions.AllowedSubtitles!).ToList())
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
            if (SubtitleSidecarHelper.IsUsingCustomFolder(_tvScoutOptions.SubtitleStorageLocation, _tvScoutOptions.CustomSubtitleFolder))
            {
                return;
            }

            string baseName = Path.GetFileNameWithoutExtension(fileInfo.Name);

            // Materialized for the same reason as RenameSubtitle above - moving a file out of the
            // directory being enumerated mutates it mid-walk.
            foreach (var (source, destinationFileName) in SubtitleSidecarHelper.ComputeMovedSidecars(fileInfo.DirectoryName!, baseName, _tvScoutOptions.AllowedSubtitles!).ToList())
            {
                string dest = Path.Combine(newPath, destinationFileName);
                MoveFile(source.FullName, dest, false);
            }
        }

        #endregion

        #region Move and Rename XBMC Meta Functions

        // Deliberately deletes rather than renames: the .nfo/.tbn content describes whatever
        // episode this file was matched to *before* this rename, which is exactly what's
        // changing - carrying it forward under the new name would leave wrong metadata/art
        // sitting under a name that now claims to be current. Deleting it lets the Save Episode
        // Metadata/poster steps in ProcessFile (which otherwise skip a file that already exists)
        // write fresh, correct content instead.
        private void RenameXBMCMeta(FileInfo fi, String NewName)
        {
            EpisodeXML e = new();
            DeleteStaleFile(e.GetNFOFilePath(fi.DirectoryName!, fi.Name.Replace(fi.Extension, "")));
            DeleteStaleFile(e.GetXBMCThumbFilePath(fi.DirectoryName!, fi.Name.Replace(fi.Extension, "")));
        }
        private void MoveXBMCMeta(FileInfo fi, string newPath)
        {
            EpisodeXML e = new();
            string baseName = fi.Name.Replace(fi.Extension, "");
            MoveIfPresent(e.GetNFOFilePath(fi.DirectoryName!, baseName), e.GetNFOFilePath(newPath, baseName));
            MoveIfPresent(e.GetXBMCThumbFilePath(fi.DirectoryName!, baseName), e.GetXBMCThumbFilePath(newPath, baseName));
        }

        // Moves a file that belongs with an episode along with it, when there is one.
        private void MoveIfPresent(string source, string destination)
        {
            if (File.Exists(source))
            {
                MoveFile(source, destination, false);
            }
        }
        #endregion

        #region Move and Rename MyMovies Meta Functions

        // Same reasoning as RenameXBMCMeta above: this episode's previous .xml/thumb describes
        // the match it *used to* have, so it's deleted rather than carried forward under the new
        // name - ProcessFile's Save Episode Metadata/poster steps then write fresh content.
        private void RenameMyMoviesMeta(FileInfo fi, String NewName)
        {
            EpisodeXML e = new();
            DeleteStaleFile(e.GetXMLFilePath(fi.DirectoryName!, fi.Name.Replace(fi.Extension, "")));
            DeleteStaleFile(e.GetMyMoviesThumbFilePath(fi.DirectoryName!));
        }
        private void MoveMyMoviesMeta(FileInfo fi, string newPath)
        {
            EpisodeXML e = new();
            string baseName = fi.Name.Replace(fi.Extension, "");
            MoveIfPresent(e.GetXMLFilePath(fi.DirectoryName!, baseName), e.GetXMLFilePath(newPath, baseName));
            MoveIfPresent(e.GetMyMoviesThumbFilePath(fi.DirectoryName!), e.GetMyMoviesThumbFilePath(newPath));
        }
        #endregion

        #region Move and Rename File Function

        private FileInfo MoveFile(string src, string dest, bool isRenameOperation) =>
            ScoutFileMover.Move(src, dest, isRenameOperation, _tvScoutOptions.OverWriteFiles, Log);

        #endregion

        #endregion

        #region Delete Stale File Functions

        // Deletes a base image plus any numbered variant ("folder.jpg", "folder1.jpg", ...) that
        // the "download all" poster/backdrop/banner options can produce, so a genuine re-match
        // doesn't leave any of a previous match's art behind for the Save Poster/Backdrop/Banner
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

        // getPosters is GetSeriesPosters at show level, GetSeasonPosters at season level - both
        // gate folder/banner/fanart identically (unconditional), only the option name differs.
        // backdrop.jpg is the odd one out, only cleaned up when the MyMovies format is enabled.
        private void DeleteStaleArtworkImages(string directory, bool getPosters)
        {
            if (getPosters)
            {
                DeleteStaleImageFamily(directory, "folder");
                DeleteStaleImageFamily(directory, "banner");
                DeleteStaleImageFamily(directory, "fanart");

                if (_tvScoutOptions.SaveMyMoviesMeta)
                {
                    DeleteStaleImageFamily(directory, "backdrop");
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

        #region Save Functions

        private void SaveMeta(string directory)
        {
            _showMatchChanged = false;
            try
            {
                bool forceUpdate = _tvScoutOptions.ForceUpdate == true;
                if (_tvScoutOptions.SaveXBMCMeta)
                {
                    string nfoPath = _tvShowXML.GetNFOFilePath(directory);
                    _showMatchChanged = ScoutMetadataWriter.SaveIfNeeded<TVShowNFO>(nfoPath, nfoPath, _tvShowXML.ID, nfo => nfo.ID, forceUpdate, false, () => _tvShowXML.SaveNFO(directory), Log);
                }

                if (_tvScoutOptions.SaveMyMoviesMeta)
                {
                    string xmlPath = _tvShowXML.GetXMLFilePath(directory);
                    ScoutMetadataWriter.SaveIfNeeded<TVShowXML>(xmlPath, xmlPath, _tvShowXML.ID, xml => xml.ID, forceUpdate, false, () => _tvShowXML.SaveXML(directory), Log);
                }
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
            }
        }

        // season.nfo (title + plot, read by Emby/Jellyfin) is written only for seasons TVDB actually
        // titled or described, and follows the same overwrite rules as tvshow.nfo: an existing file
        // is left alone unless Force Update is on or the show was re-matched.
        private void SaveSeasonMeta(string seasonDirectory, int seasonNum)
        {
            if (!_tvScoutOptions.SaveXBMCMeta
                || !_tvShowXML.Seasons.TryGetValue(seasonNum, out SeasonXML? season)
                || (string.IsNullOrEmpty(season.Name) && string.IsNullOrEmpty(season.Overview)))
            {
                return;
            }

            try
            {
                string nfoPath = TVShowXMLExtensions.GetSeasonNFOFilePath(seasonDirectory);
                if (_tvScoutOptions.ForceUpdate == true || _showMatchChanged || !File.Exists(nfoPath))
                {
                    Log(String.Format("Saving Metadata as {0}", nfoPath), MediaScoutMessage.MessageType.Task);
                    season.SaveNFO(seasonDirectory);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
            }
        }

        private async Task RefreshTvShowAsync(CancellationToken cancellationToken)
        {
            long seriesId = long.Parse(_tvShowXML.ID!);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, _tvScoutOptions.Language, cancellationToken);

            var seriesExtended = await _tvdbService.GetSeriesExtendedByIdAsync(seriesId, forceRefresh: true, includeTranslations: true, cancellationToken: cancellationToken);
            var seriesEpisodes = await _tvdbService.GetLocalizedSeriesEpisodesAsync(_tvShowXML.ID!, tvdbLanguage: tvdbLanguage, forceRefresh: true, cancellationToken: cancellationToken);
            var seriesTranslation = await _tvdbService.GetSeriesTranslationOrDefaultAsync(seriesExtended, tvdbLanguage, cancellationToken);

            _tvShowXML = seriesExtended.ToTvShowXml(seriesTranslation, tvdbLanguage);
            _tvShowXML.Seasons = seriesEpisodes.ToSeasons(_tvShowXML.ID!);
            await _tvdbService.ApplySeasonTextAsync(_tvShowXML, seriesExtended, tvdbLanguage, warning => Log(warning, MediaScoutMessage.MessageType.Warning), cancellationToken);

            string? tmdbId = seriesExtended.GetTmdbId();
            if (!string.IsNullOrEmpty(tmdbId) && int.TryParse(tmdbId, out int id))
            {
                try
                {
                    var tmdbShow = await _tmdbService.GetTVShowByIdAsync(id, _tvScoutOptions.Language, cancellationToken);
                    _tvShowXML.Rating = tmdbShow.VoteAverage.ToString(CultureInfo.InvariantCulture);
                    _tvShowXML.RatingCount = tmdbShow.VoteCount.ToString(CultureInfo.InvariantCulture);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    // TVDB's TheMovieDB.com cross-reference can be stale/incorrect, so a failed TMDB
                    // lookup here shouldn't fail the whole refresh - just leave the rating unset.
                    Log(String.Format("Could not fetch TMDB rating: {0}", ex.Message), MediaScoutMessage.MessageType.Warning);
                }

                try
                {
                    var credits = await _tmdbService.GetTvAggregateCreditsAsync(id, _tvScoutOptions.Language, cancellationToken);
                    _tvShowXML.Persons.AddRange(credits.ToCrewPersonList());
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    // TVDB has no series-level crew data (SeriesExtended.Characters is always
                    // PeopleType "Actor"), so Crew comes entirely from this TMDB lookup - a failure
                    // here shouldn't fail the whole refresh, just leave Crew empty.
                    Log(String.Format("Could not fetch TMDB crew: {0}", ex.Message), MediaScoutMessage.MessageType.Warning);
                }
            }
        }

        private async Task<PosterXML[]?> GetSeriesPosterArrayAsync(TVShowPosterType tvShowPosterType, CancellationToken cancellationToken)
        {
            var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(_tvShowXML.ID!), cancellationToken: cancellationToken);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, _tvScoutOptions.Language);

            return tvShowPosterType switch
            {
                TVShowPosterType.Poster => series.ToSeriesPosterArray(tvdbLanguage),
                TVShowPosterType.Backdrop => series.ToSeriesBackdropArray(tvdbLanguage),
                TVShowPosterType.Banner => series.ToSeriesBannerArray(tvdbLanguage),
                _ => null,
            };
        }

        private async Task<PosterXML[]?> GetSeasonPosterArrayAsync(int seasonNumber, TVShowPosterType tvShowPosterType, CancellationToken cancellationToken)
        {
            var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(_tvShowXML.ID!), cancellationToken: cancellationToken);
            var season = series.Seasons?.FirstOrDefault(s => s.Number == seasonNumber);
            if (season == null)
            {
                return null;
            }

            var seasonExtended = await _tvdbService.GetSeasonExtendedByIdAsync(season.Id, cancellationToken: cancellationToken);
            string tvdbLanguage = await LanguageHelper.ResolveTvdbLanguageCodeAsync(_tvdbService, _tvScoutOptions.Language);

            return tvShowPosterType switch
            {
                TVShowPosterType.SeasonPoster => seasonExtended.ToSeasonPosterArray(tvdbLanguage),
                TVShowPosterType.SeasonBackdrop => seasonExtended.ToSeasonBackdropArray(tvdbLanguage),
                TVShowPosterType.SeasonBanner => seasonExtended.ToSeasonBannerArray(tvdbLanguage),
                _ => null,
            };
        }

        private async Task SaveImage(string directory, string fileName, PosterXML[]? posterArray, int index, int seasonNumber, TVShowPosterType tvShowPosterType, AsyncOperation? thread = null)
        {
            Log(seasonNumber == -1 ? $"Saving {tvShowPosterType} as {fileName}" : $"Saving {tvShowPosterType} {seasonNumber} as {fileName}", MediaScoutMessage.MessageType.Task);

            string filePath = Path.Combine(directory, fileName);
            if (File.Exists(filePath) && _tvScoutOptions.ForceUpdate != true)
            {
                Log("Already Exists, skipping", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            try
            {
                CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
                posterArray ??= seasonNumber == -1
                    ? await GetSeriesPosterArrayAsync(tvShowPosterType, cancellationToken)
                    : await GetSeasonPosterArrayAsync(seasonNumber, tvShowPosterType, cancellationToken);

                if (posterArray != null && index < posterArray.Length)
                {
                    await _imageDownloadHelper.DownloadToFileAsync(posterArray[index].PosterUri!, filePath, cancellationToken);
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                else
                {
                    Log("No " + tvShowPosterType.ToString().Replace("_", seasonNumber != -1 ? " " + seasonNumber + " " : " ") + "s Found", MediaScoutMessage.MessageType.TaskWarning);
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
    }
}
