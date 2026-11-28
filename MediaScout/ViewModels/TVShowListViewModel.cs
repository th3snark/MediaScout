using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.Extensions;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.MetadataMapping;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.OpenSubtitles.Hashing;
using MediaScout.MetadataService.OpenSubtitles.Model;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Messages;
using MediaScout.Models;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Services;

namespace MediaScout.ViewModels
{
    public partial class TVShowListViewModel : ObservableObject
    {
        // The MyMovies metadata format is switched on in Settings; read live so a change applies to the next operation.
        private static bool SavesMyMoviesMeta => Properties.Settings.Default.SaveMyMoviesMeta;

        private readonly IOperationsEngine _operationsEngine;
        private readonly IMessenger _messenger;
        private readonly IMetadataSearchService _metadataSearchService;
        private readonly IDialogService _dialogService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly ITVScoutFactory _tvScoutFactory;
        private readonly IImagePickerService _imagePickerService;
        private readonly ITVDBMetadataService _tvdbService;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;
        private TVScout _tvScout = null!;
        private static readonly Random _random = new();

        // Set at the top of every gated (Strip/Fetch/Process/Change*) command below (or the shared
        // Core method it delegates to), from that command's own parameters, and read automatically
        // by Log(...). Safe as a mutable field because OperationsEngine's single-flight gate (see
        // CanRunOperation/TryBeginOperation below) guarantees only one such command runs
        // application-wide at a time.
        private TranscriptContext _context = TranscriptContext.None;

        private readonly List<IRelayCommand> _gatedCommands;

        [ObservableProperty]
        public partial TVShow? SelectedTVShow { get; set; }

        [ObservableProperty]
        public partial Episode? SelectedEpisode { get; set; }

        [ObservableProperty]
        public partial Season? SelectedSeason { get; set; }

        // Where each list's selection was, so the window can put it back after the list is rebuilt.
        [ObservableProperty]
        public partial int SelectedTVShowIndex { get; set; }

        [ObservableProperty]
        public partial int SelectedSeasonIndex { get; set; }

        [ObservableProperty]
        public partial int SelectedEpisodeIndex { get; set; }

        [ObservableProperty]
        public partial TVShowDetailView CurrentView { get; set; } = TVShowDetailView.List;

        // Field named "tVShows" (not the more natural "tvShows") so CommunityToolkit.Mvvm's
        // ObservableProperty generator - which only upper-cases the field's first character -
        // produces "TVShows" to match this codebase's "TV" acronym casing (e.g. SelectedTVShow),
        // instead of "TvShows".
        [ObservableProperty]
        public partial ObservableCollection<TVShow> TVShows { get; set; } = [];

        [ObservableProperty]
        public partial bool IsLoadingTVShows { get; set; }

        // Whether either save-format setting is on, i.e. whether Save can actually write anything
        // right now. Detection of previously-collected metadata (TVShow.Load()/Episode.Load()) is
        // unconditional, but editing/saving it should still require a format to write to - see
        // TVShowDetailPanel.xaml/TVShowEpisodesPanel.xaml's IsEnabled bindings.
        [ObservableProperty]
        public partial bool CanEditMetadata { get; set; } = Properties.Settings.Default.SaveMyMoviesMeta || Properties.Settings.Default.SaveXBMCMeta;

        public DispatchingCollection<ObservableCollection<TVShow>, TVShow> TVShowsView { get; }

        public TVShowListViewModel(IOperationsEngine operationsEngine, IMessenger messenger,
            IMetadataSearchService metadataSearchService, IDialogService dialogService, ImageDownloadHelper imageDownloadHelper,
            ITVScoutFactory tvScoutFactory, IImagePickerService imagePickerService, ITVDBMetadataService tvdbService,
            IOpenSubtitlesMetadataService openSubtitlesService, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            _operationsEngine = operationsEngine;
            _messenger = messenger;
            _metadataSearchService = metadataSearchService;
            _dialogService = dialogService;
            _imageDownloadHelper = imageDownloadHelper;
            _tvScoutFactory = tvScoutFactory;
            _imagePickerService = imagePickerService;
            _tvdbService = tvdbService;
            _openSubtitlesService = openSubtitlesService;
            _subtitleDownloadHelper = subtitleDownloadHelper;
            TVShowsView = new DispatchingCollection<ObservableCollection<TVShow>, TVShow>(TVShows, Application.Current.Dispatcher);

            _messenger.Register<TVShowListViewModel, SaveFormatSettingsChangedMessage>(this, (r, m) =>
                r.CanEditMetadata = Properties.Settings.Default.SaveMyMoviesMeta || Properties.Settings.Default.SaveXBMCMeta);

            _gatedCommands =
            [
                StripSelectedTVCommand, StripMultipleTVCommand, StripSelectedSeasonCommand, StripMultipleSeasonCommand,
                StripSelectedEpisodeCommand, StripMultipleEpisodesCommand,
                FetchSelectedTVCommand, FetchMultipleTVCommand, FetchSelectedEpisodeCommand, FetchMultipleEpisodesCommand,
                ProcessSelectedTVCommand, ProcessMultipleTVCommand, ProcessSelectedSeasonCommand, ProcessMultipleSeasonsCommand,
                ProcessSelectedEpisodeCommand, ProcessMultipleEpisodesCommand,
                ChangeSelectedTVPosterCommand, ChangeSelectedSeasonPosterCommand,
                ChangeSelectedTVBackdropCommand, ChangeSelectedSeasonBackdropCommand,
                ChangeSelectedTVBannerCommand, ChangeSelectedSeasonBannerCommand,
                ChangeEpisodePosterFromFileCommand, FetchSelectedActorThumbCommand, StripSelectedActorThumbCommand, ChangeActorThumbCommand,
                ManageEpisodeSubtitlesCommand, ChangeEpisodeSubtitleCommand,
            ];
            _operationsEngine.BusyChanged += _ =>
            {
                foreach (IRelayCommand command in _gatedCommands)
                {
                    command.NotifyCanExecuteChanged();
                }
            };
        }

        private bool CanRunOperation() => !_operationsEngine.IsBusy;

        private void Log(string text, MediaScoutMessage.MessageType type, TranscriptContext? context = null) =>
            _messenger.Send(new TranscriptLineMessage(text, type, context ?? _context));

        [RelayCommand]
        private async Task ReloadAllTVShows()
        {
            if (IsLoadingTVShows)
            {
                return;
            }

            IsLoadingTVShows = true;
            TVShows.Clear();

            _operationsEngine.ShowCancelButtons();

            AsyncOperation thread = new("Loading TV Shows");
            _operationsEngine.Threads.Add(thread);

            string[] allowedFileTypes = AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes);

            await Task.Run(() =>
            {
                foreach (string? tvFolderPath in Properties.Settings.Default.TVFolders)
                {
                    if (thread.IsCancellationRequested) return;
                    thread.WaitIfPaused();

                    if (Directory.Exists(tvFolderPath))
                    {
                        DirectoryInfo tvShowsDirectoryInfo = new(tvFolderPath!);
                        _operationsEngine.MaxValue += tvShowsDirectoryInfo.GetDirectories().Length;
                        try
                        {
                            int unsortedFilesLength = 0;
                            bool containsUnsortedFiles = false;

                            foreach (FileInfo fileInfo in tvShowsDirectoryInfo.GetFiles())
                            {
                                if (AllowedFileTypes.Contains(allowedFileTypes, fileInfo.Extension))
                                {
                                    containsUnsortedFiles = true;
                                    unsortedFilesLength++;
                                }
                            }

                            if (containsUnsortedFiles)
                            {
                                _operationsEngine.MaxValue += unsortedFilesLength;
                                TVShow tvShow = new(tvShowsDirectoryInfo.FullName, "Unsorted Episodes", true);
                                TVShows.Add(tvShow);
                            }

                            foreach (DirectoryInfo directoryInfo in tvShowsDirectoryInfo.GetDirectories().Where(folder => !LibraryFolders.IsIgnored(folder)))
                            {
                                TVShow tvShow = new(directoryInfo.FullName, directoryInfo.Name, false);
                                TVShows.Add(tvShow);
                                _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                            }
                        }
                        catch (Exception ex)
                        {
                            if (!thread.IsCancellationRequested)
                            {
                                _operationsEngine.SetTaskbarProgressStatus(TaskbarItemProgressState.Error);
                                _dialogService.ShowError(ex.Message);
                            }
                        }
                    }
                }
            });

            _operationsEngine.CompleteOperation(thread, TVShows.Count.ToString(), true);
            IsLoadingTVShows = false;
        }

        [RelayCommand]
        private void SaveTVShow()
        {
            if (SelectedTVShow == null)
            {
                return;
            }

            if (SavesMyMoviesMeta)
            {
                SelectedTVShow.TVShowXML.SaveXML(SelectedTVShow.FolderPath!);
            }

            if (Properties.Settings.Default.SaveXBMCMeta)
            {
                SelectedTVShow.TVShowNFO.Save(SelectedTVShow.NFOFile!);
            }

            SelectedTVShow.MetadataChanged = false;
        }

        [RelayCommand]
        private void SaveEpisode()
        {
            if (SelectedEpisode == null)
            {
                return;
            }

            if (SavesMyMoviesMeta)
            {
                SelectedEpisode.EpisodeXML.SaveXML(SelectedEpisode.Season!.FolderPath!, SelectedEpisode.StrippedFileName!);
            }

            if (Properties.Settings.Default.SaveXBMCMeta)
            {
                SelectedEpisode.EpisodeNFO.SaveKeepingOtherEpisodes(SelectedEpisode.NFOFile!);
            }

            SelectedEpisode.MetadataChanged = false;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripSelectedTV((TVShow TvShow, bool DeepStrip) request) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Stripping \"{0}\"", request.TvShow.Name),
                thread => StripTVShowCoreAsync(request.TvShow, request.DeepStrip, thread),
                beforeStart: ActivateTranscriptPanel);

        // Shared by StripSelectedTV (its own thread) and StripMultipleTV (one thread shared across
        // every show) - checks cancellation/pause per season (via StripSeasonCoreAsync, which in
        // turn checks per episode) rather than only once per show, since a show with many
        // seasons/episodes (e.g. a long-running series) can otherwise run for a long time with no
        // chance to Pause/Cancel between the show-level check and completion. Throws
        // OperationCanceledException if the operation was canceled partway through - the run was
        // already announced and cleaned up by CancelOperation/AbortAllThreads.
        private async Task StripTVShowCoreAsync(TVShow tvShow, bool deepStrip, AsyncOperation thread)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, FolderPath: tvShow.FolderPath);

            Log(String.Format("Stripping all of the Metadata for series \"{0}\"", tvShow.Name), MediaScoutMessage.MessageType.Task);
            string path;
            string name;

            name = "folder.jpg";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(tvShow.FolderPath!, "folder", Log); }

            name = "banner.jpg";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(tvShow.FolderPath!, "banner", Log); }

            // Strip removes whatever metadata is actually on disk regardless of the current
            // SaveMyMoviesMeta/SaveXBMCMeta settings - see MovieListViewModel.StripMovieCoreAsync's
            // equivalent comment.
            name = "backdrop.jpg";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(tvShow.FolderPath!, "backdrop", Log); }

            name = "series.xml";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = "fanart.jpg";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(tvShow.FolderPath!, "fanart", Log); }

            name = "tvshow.nfo";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = ".actors";
            path = Path.Combine(tvShow.FolderPath!, name);
            StripHelper.StripDirectory(name, path, Log);

            if (tvShow.ActorCollection != null)
            {
                for (int i = 0; i < tvShow.ActorCollection.Count; i++)
                {
                    Person person = tvShow.ActorCollection[i];
                    StripHelper.StripActorThumb(person, Log);
                    _messenger.Send(new ActorThumbChangedMessage(person));
                }
            }

            if (tvShow.SeasonCollection != null)
            {
                for (int i = 0; i < tvShow.SeasonCollection.Count; i++)
                {
                    thread.Cts.Token.ThrowIfCancellationRequested();
                    await thread.WaitIfPausedAsync();

                    await StripSeasonCoreAsync(tvShow.SeasonCollection[i], deepStrip, thread);
                }
            }

            _messenger.Send(new TVShowChangedMessage(tvShow, false));
        }

        // Strip: ask first (Ctrl held makes it a Deep Strip), then run the gated command. A No leaves everything alone.
        private bool ConfirmStrip(string message, bool deepStrip) => _dialogService.ConfirmStrip(StripPrompts.WithDeepStrip(message, deepStrip));

        public async Task ConfirmAndStripTVShowAsync(TVShow tvShow, bool deepStrip)
        {
            if (ConfirmStrip(StripPrompts.TVShow(tvShow.Name), deepStrip))
            {
                await StripSelectedTVCommand.ExecuteAsync((tvShow, deepStrip));
            }
        }

        public async Task ConfirmAndStripTVShowsAsync(ObservableCollection<TVShow> tvShows, bool deepStrip, bool isAllItems)
        {
            if (ConfirmStrip(StripPrompts.TVShows(isAllItems), deepStrip))
            {
                await StripMultipleTVCommand.ExecuteAsync((tvShows, deepStrip, isAllItems));
            }
        }

        public async Task ConfirmAndStripSeasonAsync(Season season, bool deepStrip)
        {
            if (ConfirmStrip(StripPrompts.Season(season.Name), deepStrip))
            {
                await StripSelectedSeasonCommand.ExecuteAsync((season, deepStrip));
            }
        }

        public async Task ConfirmAndStripSeasonsAsync(TVShow tvShow, ObservableCollection<Season> seasons, bool deepStrip, bool isAllItems)
        {
            if (ConfirmStrip(StripPrompts.Seasons(tvShow.Name, isAllItems), deepStrip))
            {
                await StripMultipleSeasonCommand.ExecuteAsync((seasons, deepStrip, isAllItems));
            }
        }

        public async Task ConfirmAndStripEpisodeAsync(Episode episode)
        {
            if (ConfirmStrip(StripPrompts.Episode(episode.Name), false))
            {
                await StripSelectedEpisodeCommand.ExecuteAsync(episode);
            }
        }

        public async Task ConfirmAndStripEpisodesAsync(Season season, ObservableCollection<Episode> episodes, bool isAllItems)
        {
            if (ConfirmStrip(StripPrompts.Episodes(season.Name, isAllItems), false))
            {
                await StripMultipleEpisodesCommand.ExecuteAsync((episodes, isAllItems));
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripMultipleTV((ObservableCollection<TVShow> TvShows, bool DeepStrip, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Stripping All TV Shows" : "Stripping Selected TV Shows",
                request.TvShows,
                tvShow => tvShow.Name,
                (tvShow, thread) => StripTVShowCoreAsync(tvShow, request.DeepStrip, thread),
                (text, type) => Log(text, type),
                beforeStart: ActivateTranscriptPanel,
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripSelectedSeason((Season Season, bool DeepStrip) request) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Stripping \"{0}\"", request.Season.Name),
                thread => StripSeasonCoreAsync(request.Season, request.DeepStrip, thread),
                beforeStart: ActivateTranscriptPanel);

        // Shared by StripSelectedSeason, StripTVShowCoreAsync's per-season loop, and
        // StripMultipleSeason - checks cancellation/pause per episode so a season with many
        // episodes can still be paused/canceled mid-way rather than only between whole seasons.
        // Throws OperationCanceledException if canceled partway through (see StripTVShowCoreAsync).
        private async Task StripSeasonCoreAsync(Season season, bool deepStrip, AsyncOperation thread)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, season.TVShow!.Name, Season: season.GetNumber(), SeasonTitle: season.Name, FolderPath: season.FolderPath);

            Log(String.Format("Stripping Metadata for \"{0}\"", season.Name), MediaScoutMessage.MessageType.Task);
            string name = "folder.jpg";
            string path = Path.Combine(season.FolderPath!, name);

            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(season.FolderPath!, "folder", Log); }

            name = "banner.jpg";
            path = Path.Combine(season.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(season.FolderPath!, "banner", Log); }

            // Unconditional on SaveMyMoviesMeta/SaveXBMCMeta - see StripTVShowCoreAsync's comment.
            name = "backdrop.jpg";
            path = Path.Combine(season.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(season.FolderPath!, "backdrop", Log); }

            name = "metadata";
            path = Path.Combine(season.FolderPath!, name);
            StripHelper.StripDirectory(name, path, Log);

            name = "fanart.jpg";
            path = Path.Combine(season.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(season.FolderPath!, "fanart", Log); }

            name = ".actors";
            path = Path.Combine(season.FolderPath!, name);
            StripHelper.StripDirectory(name, path, Log);

            // Unconditional on SaveXBMCMeta, like the files above - a season.nfo from an earlier run
            // must go even if the format has since been switched off.
            name = "season.nfo";
            path = TVShowXMLExtensions.GetSeasonNFOFilePath(season.FolderPath!);
            StripHelper.StripFile(name, path, Log);
            season.LoadSeasonText();

            if (season.EpisodeCollection != null)
            {
                for (int i = 0; i < season.EpisodeCollection.Count; i++)
                {
                    thread.Cts.Token.ThrowIfCancellationRequested();
                    await thread.WaitIfPausedAsync();

                    StripEpisodeCore(season.EpisodeCollection[i]);
                }
            }

            _messenger.Send(new SeasonChangedMessage(season, false));
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripMultipleSeason((ObservableCollection<Season> Seasons, bool DeepStrip, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Stripping All Seasons" : "Stripping Selected Seasons",
                request.Seasons,
                season => season.Name,
                (season, thread) => StripSeasonCoreAsync(season, request.DeepStrip, thread),
                (text, type) => Log(text, type),
                beforeStart: ActivateTranscriptPanel,
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripSelectedEpisode(Episode episode) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Stripping \"{0}\"", episode.Name),
                _ =>
                {
                    StripEpisodeCore(episode);
                    return Task.CompletedTask;
                },
                beforeStart: ActivateTranscriptPanel);

        // Shared by StripSelectedEpisode, StripSeasonCoreAsync's per-episode loop, and
        // StripMultipleEpisodes - a single episode's worth of file deletes, with no further nesting
        // so it needs no cancellation checks of its own.
        private void StripEpisodeCore(Episode episode)
        {
            FileNameHelper.TryParseTVFileName(episode.StrippedFileName!, out int seasonNumber, out int episodeNumber);
            _context = new TranscriptContext(TranscriptMediaType.TVShow, episode.Season!.TVShow!.Name,
                Season: seasonNumber != -1 ? seasonNumber : episode.Season.GetNumber(), Episode: episodeNumber != -1 ? episodeNumber : null,
                SeasonTitle: episode.Season.Name, EpisodeTitle: episode.EpisodeName,
                FolderPath: episode.Season.FolderPath, FileName: episode.Name);

            string path;
            string? name;

            // Unconditional on SaveMyMoviesMeta/SaveXBMCMeta - see StripTVShowCoreAsync's comment.
            Log(String.Format("Stripping Metadata for \"{0}\"", episode.Name), MediaScoutMessage.MessageType.Task);
            name = $"{episode.StrippedFileName}.xml";
            path = Path.Combine(episode.Season.MetadataFolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = episode.PosterFilename;
            if (!String.IsNullOrEmpty(name))
            {
                path = Path.Combine(episode.Season.MetadataFolderPath!, name);
                StripHelper.StripFile(name, path, Log);
            }

            name = $"{episode.StrippedFileName}.nfo";
            path = Path.Combine(episode.Season.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = $"{episode.StrippedFileName}.tbn";
            path = Path.Combine(episode.Season.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            _messenger.Send(new EpisodeChangedMessage(episode, false));
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripMultipleEpisodes((ObservableCollection<Episode> Episodes, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Stripping All Episodes" : "Stripping Selected Episodes",
                request.Episodes,
                episode => episode.Name,
                (episode, _) =>
                {
                    StripEpisodeCore(episode);
                    return Task.CompletedTask;
                },
                (text, type) => Log(text, type),
                beforeStart: ActivateTranscriptPanel,
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchSelectedTV(TVShow tvShow) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Fetching \"{0}\"", tvShow.Name),
                async thread =>
                {
                    if (tvShow.IsUnsortedEpisodeCollection)
                    {
                        await FetchUnsortedEpisodeCollectionAsync(thread, tvShow);
                        return DecisionType.Continue;
                    }

                    DecisionType decisionType = await FetchTVShowCoreAsync(tvShow, false, thread.CurrentItemToken);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new TVShowChangedMessage(tvShow, false));
                    }

                    return decisionType;
                });

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchMultipleTV((ObservableCollection<TVShow> TvShows, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Fetching All TV Shows" : "Fetching Selected TV Shows",
                request.TvShows,
                tvShow => tvShow.Name,
                async (tvShow, thread) =>
                {
                    if (tvShow.IsUnsortedEpisodeCollection)
                    {
                        await FetchUnsortedEpisodeCollectionAsync(thread, tvShow);
                        return DecisionType.Continue;
                    }

                    DecisionType decisionType = await FetchTVShowCoreAsync(tvShow, true, thread.CurrentItemToken);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel))
                    {
                        _messenger.Send(new TVShowChangedMessage(tvShow, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                beforeStart: ActivateTranscriptPanel);

        private async Task<DecisionType> FetchTVShowCoreAsync(TVShow tvShow, bool canUserSkip, CancellationToken cancellationToken = default)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, FolderPath: tvShow.FolderPath);

            SearchResultsDecision searchDecision = await _metadataSearchService.SearchForIdAsync(tvShow, false, tvShow.Name!, null, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);
            if (searchDecision.Decision == DecisionType.Continue)
            {
                TVShowXML selectedTVShowXML = await _metadataSearchService.GetTvShowXmlAsync(searchDecision.SelectedID!, searchDecision.SearchTerm, cancellationToken);

                if (Properties.Settings.Default.SaveXBMCMeta)
                {
                    Log(String.Format("Saving Metadata as {0}", selectedTVShowXML.GetNFOFilePath(tvShow.FolderPath!)), MediaScoutMessage.MessageType.Task);
                    try
                    {
                        selectedTVShowXML.SaveNFO(tvShow.FolderPath!);
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.Error);
                    }
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }

                if (SavesMyMoviesMeta)
                {
                    Log(String.Format("Saving Metadata as {0}", selectedTVShowXML.GetXMLFilePath(tvShow.FolderPath!)), MediaScoutMessage.MessageType.Task);
                    try
                    {
                        selectedTVShowXML.SaveXML(tvShow.FolderPath!);
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.Error);
                    }
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
            }

            return searchDecision.Decision;
        }

        private async Task FetchUnsortedEpisodeCollectionAsync(AsyncOperation thread, TVShow tvShow)
        {
            foreach (Episode episode in tvShow.UnsortedEpisodeCollection!)
            {
                if (thread.IsCancellationRequested)
                {
                    return;
                }
                await thread.WaitIfPausedAsync();
                thread.BeginItem();

                try
                {
                    DecisionType decisionType = await FetchEpisodeCoreAsync(episode, true, thread.CurrentItemToken);
                    if (decisionType == DecisionType.Skip)
                    {
                        Log(String.Format("Skipped \"{0}\"", episode.Name), MediaScoutMessage.MessageType.Warning);
                    }
                    else if (decisionType == DecisionType.Cancel)
                    {
                        _operationsEngine.CompleteOperation(thread, "Canceled", true);
                        return;
                    }
                    else
                    {
                        _messenger.Send(new EpisodeChangedMessage(episode, false));
                    }
                }
                catch (OperationCanceledException) when (!thread.IsCancellationRequested)
                {
                    Log(String.Format("Skipped (Canceled): \"{0}\"", episode.Name), MediaScoutMessage.MessageType.Warning);
                }
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchSelectedEpisode(Episode episode) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Fetching \"{0}\"", episode.Name),
                async thread =>
                {
                    DecisionType decisionType = await FetchEpisodeCoreAsync(episode, false, thread.CurrentItemToken);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new EpisodeChangedMessage(episode, false));
                    }

                    return decisionType;
                });

        private async Task<DecisionType> FetchEpisodeCoreAsync(Episode episode, bool canUserSkip, CancellationToken cancellationToken = default)
        {
            Season season = episode.Season!;
            TVShow tvShow = season.TVShow!;

            FileNameHelper.TryParseTVFileName(episode.StrippedFileName!, out int seasonID, out int episodeID);

            if (!tvShow.IsUnsortedEpisodeCollection)
            {
                seasonID = season.GetNumber();
            }

            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name,
                Season: seasonID != -1 ? seasonID : null, Episode: episodeID != -1 ? episodeID : null,
                SeasonTitle: season.Name, EpisodeTitle: episode.EpisodeName,
                FolderPath: season.FolderPath, FileName: episode.Name);

            if (episodeID == -1 || seasonID == -1)
            {
                _dialogService.ShowError("Unable to Get Episode/Season Number from File");
                return DecisionType.Skip;
            }

            string? searchTerm = tvShow.IsUnsortedEpisodeCollection ? tvShow.GetSearchTerm(episode.StrippedFileName) : null;
            string? searchObjectName = tvShow.IsUnsortedEpisodeCollection ? episode.Name : tvShow.Name;
            SearchResultsDecision searchResultsDecision = await _metadataSearchService.SearchForIdAsync(tvShow, false, searchObjectName!, searchTerm, false, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);
            if (searchResultsDecision.Decision == DecisionType.Continue)
            {
                string? id = searchResultsDecision.SelectedID;
                if (!String.IsNullOrEmpty(id))
                {
                    EpisodeXML selectedEpisodeXML = (await _metadataSearchService.GetEpisodeXmlAsync(id, seasonID, episodeID, cancellationToken))!;

                    #region Save Metadata

                    if (Properties.Settings.Default.SaveXBMCMeta)
                    {
                        string filePath = selectedEpisodeXML.GetNFOFilePath(season.FolderPath!, episode.StrippedFileName!);
                        Log(String.Format("Saving Metadata as {0}", filePath), MediaScoutMessage.MessageType.Task);
                        try
                        {
                            selectedEpisodeXML.SaveNFO(season.FolderPath!, episode.StrippedFileName!);
                        }
                        catch (Exception ex)
                        {
                            Log(ex.Message, MediaScoutMessage.MessageType.Error);
                        }
                        Log("Done", MediaScoutMessage.MessageType.TaskResult);
                    }

                    if (SavesMyMoviesMeta)
                    {
                        if (!Directory.Exists(season.MetadataFolderPath))
                        {
                            FileSystemHelper.CreateHiddenFolder(season.MetadataFolderPath!);
                        }

                        string filePath = selectedEpisodeXML.GetXMLFilePath(season.FolderPath!, episode.StrippedFileName!);
                        Log(String.Format("Saving Metadata as {0}", filePath), MediaScoutMessage.MessageType.Task);
                        try
                        {
                            selectedEpisodeXML.SaveXML(season.FolderPath!, episode.StrippedFileName!);
                        }
                        catch (Exception ex)
                        {
                            Log(ex.Message, MediaScoutMessage.MessageType.Error);
                        }
                        Log("Done", MediaScoutMessage.MessageType.TaskResult);
                    }

                    #endregion

                    #region Save Image

                    if (!String.IsNullOrEmpty(selectedEpisodeXML.PosterUrl))
                    {
                        try
                        {
                            if (Properties.Settings.Default.SaveXBMCMeta)
                            {
                                string fileName = selectedEpisodeXML.GetXBMCThumbFileName(episode.StrippedFileName!);
                                Log(String.Format("Saving Episode Poster as {0}", fileName), MediaScoutMessage.MessageType.Task);

                                string filePath = selectedEpisodeXML.GetXBMCThumbFilePath(episode.Season!.FolderPath!, episode.StrippedFileName!);
                                await _imageDownloadHelper.DownloadToFileAsync(selectedEpisodeXML.PosterUrl, filePath);

                                Log("Done", MediaScoutMessage.MessageType.TaskResult);
                            }
                            if (SavesMyMoviesMeta)
                            {
                                string fileName = selectedEpisodeXML.GetMyMoviesThumbFileName();
                                Log(String.Format("Saving Episode Poster as {0}", fileName), MediaScoutMessage.MessageType.Task);

                                string filePath = selectedEpisodeXML.GetMyMoviesThumbFilePath(episode.Season!.FolderPath!);
                                await _imageDownloadHelper.DownloadToFileAsync(selectedEpisodeXML.PosterUrl, filePath);

                                Log("Done", MediaScoutMessage.MessageType.TaskResult);
                            }
                        }
                        catch (Exception ex)
                        {
                            Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
                        }
                    }

                    #endregion
                }
            }
            return searchResultsDecision.Decision;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchMultipleEpisodes(ObservableCollection<Episode> episodes) =>
            _operationsEngine.RunBatchAsync(
                "Fetching Selected Episodes",
                episodes,
                episode => episode.Name,
                async (episode, thread) =>
                {
                    DecisionType decisionType = await FetchEpisodeCoreAsync(episode, true, thread.CurrentItemToken);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel))
                    {
                        _messenger.Send(new EpisodeChangedMessage(episode, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                beforeStart: ActivateTranscriptPanel);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessSelectedTV(TVShow tvShow) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Processing \"{0}\"", tvShow.Name),
                async thread =>
                {
                    if (tvShow.IsUnsortedEpisodeCollection)
                    {
                        return await ProcessMultipleEpisodesCoreAsync(thread, true, tvShow.SeasonCollection![0].EpisodeCollection!);
                    }

                    DecisionType decisionType = await ProcessTVShowCoreAsync(tvShow, false, thread);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new TVShowChangedMessage(tvShow, tvShow.IsDeleted));
                    }

                    return decisionType;
                },
                beforeStart: () =>
                {
                    _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, FolderPath: tvShow.FolderPath);
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                });

        private async Task<DecisionType> ProcessTVShowCoreAsync(TVShow tvShow, bool canUserSkip, AsyncOperation thread)
        {
            CancellationToken cancellationToken = thread.CurrentItemToken;
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, FolderPath: tvShow.FolderPath);

            Log(String.Format("Processing \"{0}\"", tvShow.Name), MediaScoutMessage.MessageType.Task);

            SearchResultsDecision searchResultsDecision = await _metadataSearchService.SearchForIdAsync(tvShow, false, tvShow.Name!, null, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);
            if (searchResultsDecision.Decision == DecisionType.Continue)
            {
                TVShowXML? selectedTVShowXML = null;
                try
                {
                    selectedTVShowXML = await _metadataSearchService.GetTvShowXmlAsync(searchResultsDecision.SelectedID!, searchResultsDecision.SearchTerm, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.Error);
                }

                ChooseTitle(selectedTVShowXML);

                if (selectedTVShowXML != null)
                {
                    _tvScout.TVShowXML = selectedTVShowXML;
                    await _tvScout.ProcessDirectory(tvShow.FolderPath!, thread, name => ApplyRenameAndNotify(tvShow, name));
                }
            }

            return searchResultsDecision.Decision;
        }

        // Applies the (possibly "d:"-merged) directory-name outcome of a Process run onto the
        // UI-bound TVShow and, for the normal (non-merge) case, reloads its metadata in place -
        // invoked as soon as series-level metadata is saved to disk (see TVScout.ProcessDirectory's
        // onMetadataSaved callback) so the Detail panel doesn't stay on "Not Processed" until every
        // season/episode and every image has also finished downloading.
        //
        // Deliberately calls tvShow.Load() directly rather than sending a TVShowChangedMessage:
        // that message triggers MainWindow's RebuildTVShow, which discards this TVShow instance and
        // swaps in a brand-new one - firing it here (in addition to the existing end-of-run send
        // in ProcessSelectedTV/ProcessMultipleTV) left two different TVShow instances in play, and
        // the final send's RebuildTVShow(tvShow, ...) call then failed with an
        // ArgumentOutOfRangeException because the original `tvShow` reference it still held was no
        // longer in _tvShowObservableCollection. Reloading in place also means the same
        // ImageUserControls stay alive for the rest of the run, so their existing live-reload
        // mechanism (ImageFileChangedMessage -> ImageLoader -> ImageUserControl.Reload) can
        // actually pick up each poster/backdrop/banner/actor/crew image as it's saved afterward -
        // a swap partway through was discarding and recreating those controls, which is why
        // images weren't appearing progressively before this fix either.
        private void ApplyRenameAndNotify(TVShow tvShow, string? name)
        {
            if (name == null)
            {
                return;
            }

            if (name.Substring(0, 2) != "d:")
            {
                string oldPath = tvShow.FolderPath!;
                tvShow.Name = name;
                tvShow.FolderPath = Path.Combine(new DirectoryInfo(tvShow.FolderPath!).Parent!.FullName, name);
                tvShow.FolderName = name;
                SessionActivityStore.Current.Move(oldPath, tvShow.FolderPath); // the session badges follow the folder
                tvShow.Load();

                // Load() doesn't refresh the poster/backdrop/banner images (those are wired up
                // imperatively in MainWindow's UpdateTVPoster, normally only reached via ListView
                // selection or a manual Change Poster/Backdrop/Banner pick) - reuse the same
                // TVShowImageChangedMessage those flows already send so SourcePath gets pointed at
                // the eventual destination now, before the file exists, enabling the live-reload
                // fix in TVShow.ResolveImagePath/ImageUserControl to pick it up once it's saved.
                _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Poster));
                _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Backdrop));
                _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Banner));
            }
            else
            {
                string mergedFolderName = name.Substring(2);
                string mergedFolderPath = Path.Combine(new DirectoryInfo(tvShow.FolderPath!).Parent!.FullName, mergedFolderName);
                tvShow.IsDeleted = true;
                SessionActivityStore.Current.Move(tvShow.FolderPath, mergedFolderPath);
                RefreshOrAddTVShow(mergedFolderPath, mergedFolderName);
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessMultipleTV((ObservableCollection<TVShow> TvShows, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Processing All TV Shows" : "Processing Selected TV Shows",
                request.TvShows,
                tvShow => tvShow.Name,
                async (tvShow, thread) =>
                {
                    if (tvShow.IsUnsortedEpisodeCollection)
                    {
                        return await ProcessMultipleEpisodesCoreAsync(thread, false, tvShow.SeasonCollection![0].EpisodeCollection!);
                    }

                    DecisionType decisionType = await ProcessTVShowCoreAsync(tvShow, true, thread);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel) && !tvShow.IsDeleted)
                    {
                        _messenger.Send(new TVShowChangedMessage(tvShow, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                },
                reportProgress: true,
                // Send each removal once, over a copy: the list handed in can be a snapshot (Process All and Process Selected pass copies), which the
                // handler never removes from, so waiting for a deleted item to leave it ("i--") looped forever whenever a show was merged away.
                afterItems: () =>
                {
                    foreach (TVShow deleted in request.TvShows.Where(t => t.IsDeleted).ToList())
                    {
                        _messenger.Send(new TVShowChangedMessage(deleted, true));
                    }
                });

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessSelectedSeason(Season season) =>
            _operationsEngine.RunSingleAsync(
                "Processing \"" + season.Name + "\"",
                async thread =>
                {
                    DecisionType decisionType = await ProcessSeasonCoreAsync(season, false, thread);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new SeasonChangedMessage(season, season.IsDeleted));
                    }

                    return decisionType;
                },
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                });

        // preResolvedTVShowXML lets a batch caller (ProcessMultipleSeasons) resolve the show once
        // and reuse it for every season, instead of this method re-running ResolveTVShowXmlAsync -
        // and its user-facing prompt - for every single season of a show that's obviously already
        // known. Unlike episodes, there's no "unsorted root bucket" case here - every Season in any
        // batch this is called from already belongs to one specific, known TVShow - so this always
        // gets a value from ProcessMultipleSeasons; only ProcessSelectedSeason (a genuine
        // single-item command) still resolves for itself.
        private async Task<DecisionType> ProcessSeasonCoreAsync(Season season, bool canUserSkip, AsyncOperation? thread = null, TVShowXML? preResolvedTVShowXML = null)
        {
            TVShow tvShow = season.TVShow!;

            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season.GetNumber(), SeasonTitle: season.Name, FolderPath: season.FolderPath);

            Log(String.Format("Processing \"{0}\"", season.Name), MediaScoutMessage.MessageType.Task);

            DecisionType decisionType;
            TVShowXML? selectedTVShowXML;
            if (preResolvedTVShowXML != null)
            {
                decisionType = DecisionType.Continue;
                selectedTVShowXML = preResolvedTVShowXML;
            }
            else
            {
                (decisionType, selectedTVShowXML) = await ResolveTVShowXmlAsync(tvShow, tvShow.Name!, null, canUserSkip);
            }

            if (decisionType == DecisionType.Continue && selectedTVShowXML != null)
            {
                _tvScout.TVShowXML = selectedTVShowXML;
                string name = await _tvScout.ProcessSeasonDirectory(tvShow.FolderPath!, new DirectoryInfo(season.FolderPath!), thread);
                if (name != null)
                {
                    if (name.Substring(0, 2) != "d:")
                    {
                        season.Name = name;
                        season.FolderPath = Path.Combine(tvShow.FolderPath!, name);
                    }
                    else
                    {
                        string mergedSeasonFolderName = name.Substring(2);
                        string mergedSeasonFolderPath = Path.Combine(tvShow.FolderPath!, mergedSeasonFolderName);
                        season.IsDeleted = true;
                        RefreshOrAddSeason(tvShow, mergedSeasonFolderPath, mergedSeasonFolderName);
                    }
                }
            }

            return decisionType;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessMultipleSeasons((ObservableCollection<Season> Seasons, bool IsAllItems) request)
        {
            // Resolve the show once for the whole batch instead of once per season - every
            // season here belongs to the same known show (unlike episodes/movie files, there
            // is no "unsorted root bucket" case at the season level, so this is unconditional
            // - see ProcessSeasonCoreAsync's own comment). Without this, SearchForIdAsync
            // re-prompts - or, with ForceEnterSearchTerm on (the default), always prompts -
            // on every single season even though they're obviously all the same show.
            TVShowXML? batchTVShowXML = null;

            return _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Processing All Seasons" : "Processing Selected Seasons",
                request.Seasons,
                season => season.Name,
                async (season, thread) =>
                {
                    DecisionType decisionType = await ProcessSeasonCoreAsync(season, true, thread, batchTVShowXML);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel) && !season.IsDeleted)
                    {
                        _messenger.Send(new SeasonChangedMessage(season, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                },
                reportProgress: true,
                prepare: async thread =>
                {
                    TVShow batchTVShow = request.Seasons[0].TVShow!;
                    (DecisionType showDecision, TVShowXML? showXML) = await ResolveTVShowXmlAsync(batchTVShow, batchTVShow.Name!, null, true, thread.CurrentItemToken);
                    if (showDecision != DecisionType.Continue || showXML == null)
                    {
                        if (showDecision == DecisionType.Cancel)
                        {
                            return DecisionType.Cancel;
                        }

                        Log(String.Format("Skipped \"{0}\" - {1} season(s)", batchTVShow.Name, request.Seasons.Count), MediaScoutMessage.MessageType.Warning);
                        return DecisionType.Skip;
                    }

                    batchTVShowXML = showXML;
                    return DecisionType.Continue;
                },
                afterItems: () =>
                {
                    foreach (Season deleted in request.Seasons.Where(s => s.IsDeleted).ToList())
                    {
                        _messenger.Send(new SeasonChangedMessage(deleted, true));
                    }
                },
                emptyMessage: "Nothing to process");
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessSelectedEpisode(Episode episode) =>
            _operationsEngine.RunSingleAsync(
                "Processing \"" + episode.Name + "\"",
                async thread =>
                {
                    Season season = episode.Season!;
                    TVShow tvShow = season.TVShow!;

                    DecisionType decisionType = await ProcessEpisodeCoreAsync(episode, false, thread);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new EpisodeChangedMessage(episode, episode.IsDeleted));
                        if (episode.IsDeleted && season.EpisodeCollection!.Count == 0)
                        {
                            if (tvShow.IsUnsortedEpisodeCollection)
                            {
                                _messenger.Send(new TVShowChangedMessage(tvShow, true));
                            }
                            else if (season.IsUnsortedEpisodeCollection)
                            {
                                _messenger.Send(new SeasonChangedMessage(season, true));
                            }
                        }
                    }

                    return decisionType;
                },
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                });

        // Resolves the show-level TVShowXML via a metadata search (prompting the user if necessary,
        // depending on ForceEnterSearchTerm/SilentMode) - shared by ProcessEpisodeCoreAsync's
        // per-episode fallback and ProcessMultipleEpisodesCoreAsync's once-per-batch resolution, so
        // both paths agree on exactly how a show gets matched.
        private async Task<(DecisionType Decision, TVShowXML? XML)> ResolveTVShowXmlAsync(TVShow tvShow, string searchObjectName, string? searchTerm, bool canUserSkip, CancellationToken cancellationToken = default)
        {
            SearchResultsDecision searchResultsDecision = await _metadataSearchService.SearchForIdAsync(tvShow, false, searchObjectName, searchTerm, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);

            TVShowXML? selectedTVShowXML = null;
            if (searchResultsDecision.Decision == DecisionType.Continue && !String.IsNullOrEmpty(searchResultsDecision.SelectedID))
            {
                try
                {
                    selectedTVShowXML = await _metadataSearchService.GetTvShowXmlAsync(searchResultsDecision.SelectedID, searchResultsDecision.SearchTerm, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.Error);
                }

                ChooseTitle(selectedTVShowXML);
            }

            return (searchResultsDecision.Decision, selectedTVShowXML);
        }

        // Like the movie title chooser: asks only when the user has turned "Auto Select TV Show Title" off and TVDB knows the
        // show by other names too. Left on (the default) it never interrupts a run and the title TVDB returns is used.
        private void ChooseTitle(TVShowXML? tvShowXML)
        {
            if (tvShowXML != null && !Properties.Settings.Default.AutoSelectTVShowTitle && tvShowXML.AlternativeTitles.Count > 0)
            {
                tvShowXML.Title = _dialogService.ShowTitleSelection(tvShowXML) ?? tvShowXML.Title;
            }
        }

        // preResolvedTVShowXML lets a batch caller (ProcessMultipleEpisodesCoreAsync) resolve the
        // show once and reuse it for every episode, instead of this method re-running
        // ResolveTVShowXmlAsync - and its user-facing prompt - for every single episode of a show
        // that's obviously already known. Left null, this falls back to resolving per-episode, which
        // is still correct (and necessary) for the genuinely-unsorted root bucket, where each file
        // can be a different show.
        private async Task<DecisionType> ProcessEpisodeCoreAsync(Episode episode, bool canUserSkip, AsyncOperation? thread = null, TVShowXML? preResolvedTVShowXML = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            Season season = episode.Season!;
            TVShow tvShow = season.TVShow!;

            int seasonNumber;
            string? searchTerm;
            string? searchObjectName;
            if (tvShow.IsUnsortedEpisodeCollection)
            {
                seasonNumber = -1;
                searchTerm = tvShow.GetSearchTerm(episode.StrippedFileName);
                searchObjectName = episode.Name;
            }
            else
            {
                seasonNumber = season.GetNumber();
                searchTerm = null;
                searchObjectName = tvShow.Name;
            }

            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name,
                Season: seasonNumber != -1 ? seasonNumber : null, SeasonTitle: season.Name, EpisodeTitle: episode.EpisodeName,
                FolderPath: Path.GetDirectoryName(episode.FilePath), FileName: Path.GetFileName(episode.FilePath));

            Log(String.Format("Processing \"{0}\"", episode.Name), MediaScoutMessage.MessageType.Task);

            DecisionType decisionType;
            TVShowXML? selectedTVShowXML;
            if (preResolvedTVShowXML != null)
            {
                decisionType = DecisionType.Continue;
                selectedTVShowXML = preResolvedTVShowXML;
            }
            else
            {
                (decisionType, selectedTVShowXML) = await ResolveTVShowXmlAsync(tvShow, searchObjectName!, searchTerm, canUserSkip, cancellationToken);
            }

            if (decisionType == DecisionType.Continue && selectedTVShowXML != null)
            {
                _tvScout.TVShowXML = selectedTVShowXML;
                string? name = await _tvScout.ProcessEpisode(tvShow.FolderPath!, new FileInfo(episode.FilePath!), seasonNumber, !tvShow.IsUnsortedEpisodeCollection, thread);
                if (name != null)
                {
                    if (tvShow.IsUnsortedEpisodeCollection)
                    {
                        episode.IsDeleted = true;
                        string? showDirectory = _tvScout.LastProcessedShowDirectory;
                        if (!String.IsNullOrEmpty(showDirectory))
                        {
                            RefreshOrAddTVShow(showDirectory, new DirectoryInfo(showDirectory).Name);
                        }
                    }
                    else if (season.IsUnsortedEpisodeCollection)
                    {
                        episode.IsDeleted = true;
                        string? episodeDirectory = _tvScout.LastProcessedEpisodeDirectory;
                        if (!String.IsNullOrEmpty(episodeDirectory))
                        {
                            RefreshOrAddSeason(tvShow, episodeDirectory, new DirectoryInfo(episodeDirectory).Name);
                        }
                    }
                    else
                    {
                        episode.Name = name;
                        episode.FilePath = Path.Combine(episode.Season!.FolderPath!, episode.Name);
                    }
                }
            }

            return decisionType;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessMultipleEpisodes((ObservableCollection<Episode> Episodes, bool IsAllItems) request) =>
            _operationsEngine.RunSingleAsync(
                request.IsAllItems ? "Processing All Episodes" : "Processing Selected Episodes",
                thread =>
                {
                    Log(String.Format("{0} - {1} item(s)", thread.Name, request.Episodes.Count), MediaScoutMessage.MessageType.Task);
                    return ProcessMultipleEpisodesCoreAsync(thread, true, request.Episodes);
                },
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _tvScout = _tvScoutFactory.Create(Log);
                });

        // Shared by ProcessMultipleEpisodes and ProcessSelectedTV/ProcessMultipleTV (for a show's
        // unsorted-episode collection) - called directly with the caller's own thread/gate already
        // held, so it must not re-enter TryBeginOperation itself. Returns Cancel when the run was
        // canceled through a dialog, for the caller to announce; Continue otherwise.
        private async Task<DecisionType> ProcessMultipleEpisodesCoreAsync(AsyncOperation thread, bool removeTVShowOrSeason, ObservableCollection<Episode> episodes)
        {
            if (episodes.Count == 0)
            {
                Log("Nothing to process", MediaScoutMessage.MessageType.Warning);
                return DecisionType.Continue;
            }

            Season season = episodes[0].Season!;
            TVShow tvShow = season.TVShow!;

            // Resolve the show once for the whole batch instead of once per episode - every episode
            // here belongs to the same already-known show. Only the root "unsorted" bucket (where
            // each file can be a *different* show - see tvShow.IsUnsortedEpisodeCollection's own
            // branching in ProcessEpisodeCoreAsync) still needs independent per-episode resolution,
            // so that case is left alone (preResolvedTVShowXML stays null and each episode falls
            // back to resolving itself). Without this, SearchForIdAsync re-prompts - or, with
            // ForceEnterSearchTerm on (the default), always prompts - on every single episode even
            // though they're obviously all the same show.
            TVShowXML? batchTVShowXML = null;
            if (!tvShow.IsUnsortedEpisodeCollection)
            {
                (DecisionType showDecision, TVShowXML? showXML) = await ResolveTVShowXmlAsync(tvShow, tvShow.Name!, null, true, thread.CurrentItemToken);
                if (showDecision != DecisionType.Continue || showXML == null)
                {
                    if (showDecision == DecisionType.Cancel)
                    {
                        return DecisionType.Cancel;
                    }

                    Log(String.Format("Skipped \"{0}\" - {1} episode(s)", tvShow.Name, episodes.Count), MediaScoutMessage.MessageType.Warning);
                    return DecisionType.Continue;
                }
                batchTVShowXML = showXML;
            }

            DecisionType walked = await _operationsEngine.ForEachItemAsync(
                thread,
                episodes,
                episode => episode.Name,
                async (episode, itemThread) =>
                {
                    DecisionType decisionType = await ProcessEpisodeCoreAsync(episode, true, itemThread, batchTVShowXML);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel) && !episode.IsDeleted)
                    {
                        _messenger.Send(new EpisodeChangedMessage(episode, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                reportProgress: true);
            if (walked == DecisionType.Cancel)
            {
                return DecisionType.Cancel;
            }

            foreach (Episode deleted in episodes.Where(e => e.IsDeleted).ToList())
            {
                _messenger.Send(new EpisodeChangedMessage(deleted, true));
            }

            if (episodes.Count == 0)
            {
                if (tvShow.IsUnsortedEpisodeCollection)
                {
                    tvShow.IsDeleted = true;
                    if (removeTVShowOrSeason)
                    {
                        _messenger.Send(new TVShowChangedMessage(tvShow, true));
                    }
                }
                else if (season.IsUnsortedEpisodeCollection)
                {
                    season.IsDeleted = true;
                    if (removeTVShowOrSeason)
                    {
                        _messenger.Send(new SeasonChangedMessage(season, true));
                    }
                }
            }

            return DecisionType.Continue;
        }

        private void RefreshOrAddTVShow(string folderPath, string folderName)
        {
            TVShow? existing = TVShows.FirstOrDefault(t =>
                !t.IsUnsortedEpisodeCollection && string.Equals(t.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _messenger.Send(new TVShowChangedMessage(existing, false));
            }
            else if (Directory.Exists(folderPath))
            {
                TVShows.Add(new TVShow(folderPath, folderName, false));
            }
        }

        private void RefreshOrAddSeason(TVShow tvShow, string folderPath, string folderName)
        {
            Season? existing = tvShow.SeasonCollection!.FirstOrDefault(s =>
                !s.IsUnsortedEpisodeCollection && string.Equals(s.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _messenger.Send(new SeasonChangedMessage(existing, false));
            }
            else if (Directory.Exists(folderPath))
            {
                Season.InsertInOrder(tvShow.SeasonCollection!, new Season(folderPath, folderName, tvShow, false));
            }
        }

        private void ActivateTranscriptPanel() => _messenger.Send(new ActivateTranscriptPanelMessage());

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedTVPoster(TVShow tvShow) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonPosterAsync(tvShow, null));

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedSeasonPoster(Season season) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonPosterAsync(season.TVShow!, season));

        private async Task ChangeTVOrSeasonPosterAsync(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            string filePath = season != null ? Path.Combine(season.FolderPath!, "folder.jpg") : Path.Combine(tvShow.FolderPath!, "folder.jpg");
            string? id = (await _metadataSearchService.SearchForIdAsync(tvShow, false, tvShow.Name!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;

            if (id != null)
            {
                await _imagePickerService.ShowPosterDialogAsync(tvShow, id, false, season, filePath);
            }
        }

        [RelayCommand]
        private void RemoveSelectedTVPoster(TVShow tvShow) => RemoveTVOrSeasonPoster(tvShow, null);

        [RelayCommand]
        private void RemoveSelectedSeasonPoster(Season season) => RemoveTVOrSeasonPoster(season.TVShow!, season);

        private void RemoveTVOrSeasonPoster(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            bool isSeason = season != null;
            string filePath = isSeason ? Path.Combine(season!.FolderPath!, "folder.jpg") : Path.Combine(tvShow.FolderPath!, "folder.jpg");

            try
            {
                if (File.Exists(filePath))
                {
                    FileSystemHelper.DeleteFile(filePath, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(filePath);
                Log("Poster Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Poster: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                if (isSeason)
                {
                    _messenger.Send(new SeasonImageChangedMessage(season!, TVShowPosterType.SeasonPoster));
                }
                else
                {
                    _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Poster));
                }
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedTVBackdrop(TVShow tvShow) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonBackdropAsync(tvShow, null));

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedSeasonBackdrop(Season season) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonBackdropAsync(season.TVShow!, season));

        private async Task ChangeTVOrSeasonBackdropAsync(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            bool isSeason = season != null;
            string file;
            string file1;
            if (isSeason)
            {
                file = Path.Combine(season!.FolderPath!, "backdrop.jpg");
                file1 = Path.Combine(season.FolderPath!, "fanart.jpg");
            }
            else
            {
                file = Path.Combine(tvShow.FolderPath!, "backdrop.jpg");
                file1 = Path.Combine(tvShow.FolderPath!, "fanart.jpg");
            }

            string? id = (await _metadataSearchService.SearchForIdAsync(tvShow, false, tvShow.Name!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;

            if (id != null)
            {
                await _imagePickerService.ShowBackdropDialogAsync(tvShow, id, false, season, file, file1);
            }
        }

        [RelayCommand]
        private void RemoveSelectedTVBackdrop(TVShow tvShow) => RemoveTVOrSeasonBackdrop(tvShow, null);

        [RelayCommand]
        private void RemoveSelectedSeasonBackdrop(Season season) => RemoveTVOrSeasonBackdrop(season.TVShow!, season);

        private void RemoveTVOrSeasonBackdrop(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            bool isSeason = season != null;
            string file = isSeason ? Path.Combine(season!.FolderPath!, "backdrop.jpg") : Path.Combine(tvShow.FolderPath!, "backdrop.jpg");
            string file1 = isSeason ? Path.Combine(season!.FolderPath!, "fanart.jpg") : Path.Combine(tvShow.FolderPath!, "fanart.jpg");

            try
            {
                if (File.Exists(file))
                {
                    FileSystemHelper.DeleteFile(file, sendToRecycleBin: true);
                }

                if (File.Exists(file1))
                {
                    FileSystemHelper.DeleteFile(file1, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(file);
                ImageLoader.NotifyFileChanged(file1);
                Log("Backdrop Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                if (isSeason)
                {
                    _messenger.Send(new SeasonImageChangedMessage(season!, TVShowPosterType.SeasonBackdrop));
                }
                else
                {
                    _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Backdrop));
                }
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedTVBanner(TVShow tvShow) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonBannerAsync(tvShow, null));

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeSelectedSeasonBanner(Season season) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeTVOrSeasonBannerAsync(season.TVShow!, season));

        private async Task ChangeTVOrSeasonBannerAsync(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            bool isSeason = season != null;
            string filePath = isSeason ? Path.Combine(season!.FolderPath!, "banner.jpg") : Path.Combine(tvShow.FolderPath!, "banner.jpg");

            string? id = (await _metadataSearchService.SearchForIdAsync(tvShow, false, tvShow.Name!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;

            if (id != null)
            {
                await _imagePickerService.ShowBannerDialogAsync(tvShow, season, id, filePath);
            }
        }

        [RelayCommand]
        private void RemoveSelectedTVBanner(TVShow tvShow) => RemoveTVOrSeasonBanner(tvShow, null);

        [RelayCommand]
        private void RemoveSelectedSeasonBanner(Season season) => RemoveTVOrSeasonBanner(season.TVShow!, season);

        private void RemoveTVOrSeasonBanner(TVShow tvShow, Season? season)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: season?.GetNumber(), SeasonTitle: season?.Name, FolderPath: season?.FolderPath ?? tvShow.FolderPath);

            bool isSeason = season != null;
            string filePath = isSeason ? Path.Combine(season!.FolderPath!, "banner.jpg") : Path.Combine(tvShow.FolderPath!, "banner.jpg");

            try
            {
                if (File.Exists(filePath))
                {
                    FileSystemHelper.DeleteFile(filePath, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(filePath);
                Log("Banner Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Banner: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                if (isSeason)
                {
                    _messenger.Send(new SeasonImageChangedMessage(season!, TVShowPosterType.SeasonBanner));
                }
                else
                {
                    _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Banner));
                }
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeEpisodePosterFromFile(Episode episode)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                _context = new TranscriptContext(TranscriptMediaType.TVShow, episode.Season!.TVShow!.Name, Season: episode.Season.GetNumber(), SeasonTitle: episode.Season.Name, EpisodeTitle: episode.EpisodeName, FolderPath: episode.Season.FolderPath, FileName: episode.Name);

                double positionPercent = _random.Next(5, 50) / 100.0;

                if (!FFmpegProvisioningHelper.IsProvisioned())
                {
                    Log("Downloading FFmpeg (one-time setup)", MediaScoutMessage.MessageType.Task);
                }

                if (Properties.Settings.Default.SaveXBMCMeta)
                {
                    string fileName = $"{Path.GetFileNameWithoutExtension(episode.FilePath)}.tbn";
                    Log(String.Format("Saving Episode Poster as {0}", fileName), MediaScoutMessage.MessageType.Task);
                    try
                    {
                        string thumbFilePath = Path.Combine(episode.Season!.FolderPath!, fileName);
                        if (await VideoFileHelper.SaveThumbAsync(episode.FilePath!, thumbFilePath, positionPercent))
                        {
                            ImageLoader.NotifyFileChanged(thumbFilePath);
                            Log("Done", MediaScoutMessage.MessageType.Task);

                            _messenger.Send(new EpisodePosterImageChangedMessage(episode, fileName));
                        }
                        else
                        {
                            Log("Unable to extract a thumbnail from this file", MediaScoutMessage.MessageType.TaskError);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
                    }
                }

                if (SavesMyMoviesMeta)
                {
                    if (!Directory.Exists(episode.Season!.MetadataFolderPath))
                    {
                        FileSystemHelper.CreateHiddenFolder(episode.Season.MetadataFolderPath!);
                    }

                    string fileName;
                    if (episode.ID != null)
                    {
                        fileName = $"{episode.ID}.jpg";
                    }
                    else
                    {
                        fileName = $"{Path.GetFileNameWithoutExtension(episode.FilePath)}.jpg";
                    }
                    Log(String.Format("Saving Episode Poster as {0}", fileName), MediaScoutMessage.MessageType.Task);

                    try
                    {
                        string thumbFilePath = Path.Combine(episode.Season!.MetadataFolderPath!, fileName);
                        if (await VideoFileHelper.SaveThumbAsync(episode.FilePath!, thumbFilePath, positionPercent))
                        {
                            ImageLoader.NotifyFileChanged(thumbFilePath);
                            Log("Done", MediaScoutMessage.MessageType.Task);

                            _messenger.Send(new EpisodePosterImageChangedMessage(episode, fileName));
                        }
                        else
                        {
                            Log("Unable to extract a thumbnail from this file", MediaScoutMessage.MessageType.TaskError);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.TaskError);
                    }
                }
            });
        }

        [RelayCommand]
        private void RemoveSelectedEpisodePoster(Episode episode)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, episode.Season!.TVShow!.Name, Season: episode.Season.GetNumber(), SeasonTitle: episode.Season.Name, EpisodeTitle: episode.EpisodeName, FolderPath: episode.Season.FolderPath, FileName: episode.Name);

            try
            {
                string tbnFileName = $"{Path.GetFileNameWithoutExtension(episode.FilePath)}.tbn";
                string tbnPath = Path.Combine(episode.Season.MetadataFolderPath!, tbnFileName);
                if (File.Exists(tbnPath))
                {
                    FileSystemHelper.DeleteFile(tbnPath, sendToRecycleBin: true);
                }

                string tbnPathLegacy = Path.Combine(episode.Season.FolderPath!, tbnFileName);
                if (File.Exists(tbnPathLegacy))
                {
                    FileSystemHelper.DeleteFile(tbnPathLegacy, sendToRecycleBin: true);
                }

                string myMoviesFileName = episode.ID != null
                    ? $"{episode.ID}.jpg"
                    : $"{Path.GetFileNameWithoutExtension(episode.FilePath)}.jpg";
                string myMoviesPath = Path.Combine(episode.Season.MetadataFolderPath!, myMoviesFileName);
                if (File.Exists(myMoviesPath))
                {
                    FileSystemHelper.DeleteFile(myMoviesPath, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(tbnPath);
                ImageLoader.NotifyFileChanged(tbnPathLegacy);
                ImageLoader.NotifyFileChanged(myMoviesPath);

                episode.PosterFilename = null;
                Log("Poster Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Poster: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                _messenger.Send(new EpisodePosterImageChangedMessage(episode, null));
            }
        }

        #region Episode Subtitles

        // Gated like the Change Poster/Backdrop commands (a modal dialog, not an instant action)
        // rather than RemoveSelectedEpisodePoster's ungated shape - SubtitleManagementDialog itself
        // deletes/refetches files, so it shouldn't be able to overlap with a batch Fetch/Process/Strip
        // touching the same episode.
        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private void ManageEpisodeSubtitles(Episode episode)
        {
            _operationsEngine.RunExclusive(() =>
            {
                FileNameHelper.TryParseTVFileName(episode.StrippedFileName!, out int seasonNumber, out int episodeNumber);
                _context = new TranscriptContext(TranscriptMediaType.TVShow, episode.Season!.TVShow!.Name,
                    Season: seasonNumber != -1 ? seasonNumber : episode.Season.GetNumber(), Episode: episodeNumber != -1 ? episodeNumber : null,
                    SeasonTitle: episode.Season.Name, EpisodeTitle: episode.EpisodeName, FolderPath: episode.Season.FolderPath, FileName: episode.Name);

                SubtitleStorageLocation storageLocation = SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation);
                string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(
                    Path.GetDirectoryName(episode.FilePath)!,
                    storageLocation,
                    Properties.Settings.Default.CustomSubtitleFolder);

                _dialogService.ShowSubtitleManagement(
                    _context,
                    episode.FilePath!,
                    sidecarDirectory,
                    Properties.Settings.Default.AllowedSubtitles.Split(';'),
                    SubtitleSidecarHelper.IsUsingCustomFolder(storageLocation, Properties.Settings.Default.CustomSubtitleFolder));
            });
        }

        // Mirrors MovieListViewModel.ChangeMovieFileSubtitle's shape (search -> show a picker ->
        // download the choice) rather than TVScout's silent auto-select path - the manual counterpart
        // SubtitleManagementDialog's own doc comment says doesn't exist yet.
        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeEpisodeSubtitle(Episode episode)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                // A cancellable operation of its own, so the cancel bar can stop the search and the download.
                _operationsEngine.ShowCancelButtons();
                AsyncOperation thread = new("Searching for Subtitles");
                _operationsEngine.Threads.Add(thread);
                try
                {
                    await ChangeEpisodeSubtitleCoreAsync(episode, thread.Cts.Token);
                    _operationsEngine.CompleteOperation(thread, "Done", true);
                }
                catch (Exception ex)
                {
                    _operationsEngine.ReportOperationException(thread, ex);
                }
            });
        }

        private async Task ChangeEpisodeSubtitleCoreAsync(Episode episode, CancellationToken cancellationToken)
        {
            _context = new TranscriptContext(TranscriptMediaType.TVShow, episode.Season!.TVShow!.Name, Season: episode.Season.GetNumber(), SeasonTitle: episode.Season.Name, EpisodeTitle: episode.EpisodeName, FolderPath: episode.Season.FolderPath, FileName: episode.Name);

            TVShowXML showXml = episode.Season.TVShow.TVShowXML;
            if (string.IsNullOrEmpty(showXml.IMDBID))
            {
                Log("Show has no IMDb ID to search by - Fetch or Process this show first", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            // Parsed from the file name rather than episode.EpisodeXML.SeasonNumber/EpisodeNumber -
            // that XML sidecar is only ever written when SaveMyMoviesMeta is on, so for the more
            // common NFO-only setup it's still at its unpopulated default and this would always
            // warn, even for an already-processed, correctly-matched episode. Mirrors
            // Episode.DisplayNumberLabel's own reasoning for preferring the file name.
            if (!FileNameHelper.TryParseTVFileName(episode.StrippedFileName ?? episode.Name ?? "", out int seasonNumber, out int episodeNumber))
            {
                Log("Episode has no season/episode number to search by", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            string? movieHash;
            try
            {
                movieHash = await OpenSubtitlesHasher.ComputeHashAsync(episode.FilePath!);
            }
            catch (Exception ex)
            {
                Log(String.Format("Could not compute file hash for subtitle matching: {0}", ex.Message), MediaScoutMessage.MessageType.TaskWarning);
                movieHash = null;
            }

            string[] languages = Properties.Settings.Default.SubtitleLanguages.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is { Length: > 0 } configuredLanguages
                ? configuredLanguages
                : ["en"];

            Log("Searching for Subtitles", MediaScoutMessage.MessageType.Task);

            SubtitleSearchResponse response;
            try
            {
                response = await _openSubtitlesService.SearchSubtitlesAsync(SubtitleSearchQueryHelper.BuildForEpisode(showXml, seasonNumber, episodeNumber, movieHash, languages), cancellationToken);
            }
            catch (Exception ex)
            {
                Log(ex.Message, MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            if (response.Data == null || response.Data.Count == 0)
            {
                Log("No subtitles found", MediaScoutMessage.MessageType.TaskResult);
                return;
            }

            Subtitle? selected = _dialogService.ShowSubtitleSelection(_context.ItemName!, response.Data);
            if (selected?.Attributes?.Files is not { Count: > 0 })
            {
                return;
            }

            SubtitleStorageLocation storageLocation = SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation);
            string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(
                Path.GetDirectoryName(episode.FilePath)!,
                storageLocation,
                Properties.Settings.Default.CustomSubtitleFolder);

            bool downloaded = await _subtitleDownloadHelper.DownloadCandidateAsync(
               selected, selected.Attributes.Language ?? "und", SubtitleSelectionHelper.DeriveVariant(selected.Attributes),
               Path.GetFileNameWithoutExtension(episode.FilePath!), sidecarDirectory, episode.FilePath!,
               Properties.Settings.Default.AllowedSubtitles.Split(';'), storageLocation, Properties.Settings.Default.CustomSubtitleFolder,
               (text, type) => Log(text, type), cancellationToken);

            if (!downloaded)
            {
                Log("If a subtitle already exists for this language/variant, delete it via Manage Subtitles... first to replace it", MediaScoutMessage.MessageType.TaskWarning);
            }
        }

        #endregion

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task FetchSelectedActorThumb(Person person)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                _context = new TranscriptContext(TranscriptMediaType.TVShow, person.TVShow!.Name, FolderPath: person.TVShow.FolderPath);
                _operationsEngine.ShowCancelButtons();

                AsyncOperation thread = new(String.Format("Fetching \"{0}\"", person.Name));
                _operationsEngine.Threads.Add(thread);

                System.Collections.Generic.List<PersonXML> personXMLList;
                try
                {
                    var series = await _tvdbService.GetSeriesExtendedByIdAsync(long.Parse(person.TVShow!.ID!), cancellationToken: thread.Cts.Token);
                    personXMLList = series.ToTvShowXml().Persons;
                }
                catch (OperationCanceledException)
                {
                    _operationsEngine.CompleteOperation(thread, "Canceled", true);
                    return;
                }
                catch (Exception ex)
                {
                    _dialogService.ShowError(ex.Message);
                    _operationsEngine.CompleteOperation(thread, "Error", true);
                    return;
                }

                try
                {
                    if (personXMLList != null && personXMLList.Count > 0)
                    {
                        foreach (PersonXML personXML in personXMLList)
                        {
                            if (person.Name == personXML.Name)
                            {
                                if (Properties.Settings.Default.SaveXBMCMeta)
                                {
                                    Log(String.Format("Saving {0} Image in {1}", personXML.Name, personXML.GetXBMCDirectory()), MediaScoutMessage.MessageType.Task);
                                    string actorsDir = person.XBMCFolderPath!;

                                    if (!Directory.Exists(actorsDir))
                                    {
                                        FileSystemHelper.CreateHiddenFolder(actorsDir);
                                    }

                                    if (!String.IsNullOrEmpty(personXML.Thumb))
                                    {
                                        string fileName = personXML.GetXBMCFileName();
                                        string filePath = Path.Combine(actorsDir, fileName);

                                        await _imageDownloadHelper.DownloadToFileAsync(personXML.Thumb, filePath, thread.Cts.Token);

                                        Log("Done", MediaScoutMessage.MessageType.TaskResult);
                                    }
                                    else
                                    {
                                        Log("Image Not Found", MediaScoutMessage.MessageType.TaskError);
                                    }
                                }

                                if (Properties.Settings.Default.SaveMyMoviesMeta && Properties.Settings.Default.ImagesByNameEnabled)
                                {
                                    Log(String.Format(@"Saving {0} Image in ImagesByName\{1}", personXML.Name, personXML.GetMyMoviesDirectory()), MediaScoutMessage.MessageType.Task);
                                    if (Directory.Exists(Properties.Settings.Default.ImagesByNameLocation))
                                    {
                                        if (!String.IsNullOrEmpty(personXML.Thumb))
                                        {
                                            string actorsDirectory = Path.Combine(person.MyMoviesFolderPath!, personXML.GetMyMoviesDirectory());
                                            string filePath = Path.Combine(actorsDirectory, personXML.GetMyMoviesFileName());

                                            if (!Directory.Exists(actorsDirectory))
                                            {
                                                Directory.CreateDirectory(actorsDirectory);
                                            }

                                            await _imageDownloadHelper.DownloadToFileAsync(personXML.Thumb, filePath, thread.Cts.Token);

                                            Log("Done", MediaScoutMessage.MessageType.TaskResult);
                                        }
                                        else
                                        {
                                            Log("Image Not Found", MediaScoutMessage.MessageType.TaskError);
                                        }
                                    }
                                    else
                                    {
                                        Log("ImagesByName Location Not Defined", MediaScoutMessage.MessageType.TaskError);
                                    }
                                }

                                person.TVShow.LoadActorsThumb(person);

                                break;
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    _operationsEngine.CompleteOperation(thread, "Canceled", true);
                    return;
                }

                _operationsEngine.CompleteOperation(thread, "Done", true);
            });
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private void StripSelectedActorThumb(Person person)
        {
            _operationsEngine.RunExclusive(() =>
            {
                _context = new TranscriptContext(TranscriptMediaType.TVShow, person.TVShow!.Name, FolderPath: person.TVShow.FolderPath);
                StripHelper.StripActorThumb(person, Log);
                _messenger.Send(new ActorThumbChangedMessage(person));
            });
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeActorThumb(Person person)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                _context = new TranscriptContext(TranscriptMediaType.TVShow, person.TVShow!.Name, FolderPath: person.TVShow.FolderPath);

                string? filePath1 = null;
                string? filePath2 = null;

                if (Properties.Settings.Default.SaveXBMCMeta)
                {
                    filePath1 = Path.Combine(person.XBMCFolderPath!, person.XBMCFileName!);
                    if (!Directory.Exists(person.XBMCFolderPath))
                    {
                        FileSystemHelper.CreateHiddenFolder(person.XBMCFolderPath!);
                    }
                }

                if (SavesMyMoviesMeta)
                {
                    filePath2 = Path.Combine(person.MyMoviesFolderPath!, "folder.jpg");
                    string directory = Path.GetDirectoryName(filePath2)!;
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }
                }

                var (decision, selectedActor, selectedPosterXML, selectedPoster) =
                    _dialogService.ShowChangePersonImageDialog(person.TVShow!.ID!, person.Name, null, false);

                // "Download All" isn't offered for TV actors (see ChangePersonImageDialog's
                // btnDownloadAll gating) - unlike Movies, nothing here can re-derive the TVDB-thumb +
                // TMDB name-search gallery LoadPosters() builds for the dialog's own display.
                if (decision == ImageWindowDecisionbType.PosterSelected)
                {
                    try
                    {
                        if (Properties.Settings.Default.SaveXBMCMeta)
                        {
                            string fileName = Path.GetFileName(filePath1)!;
                            string directory = selectedActor!.GetXBMCDirectory();

                            Log(String.Format("Saving {0} Image in {1} as {2}", person.Name, directory, fileName), MediaScoutMessage.MessageType.Task);
                            await _imageDownloadHelper.DownloadToFileAsync(selectedPosterXML!.PosterUri!, filePath1!);
                        }

                        if (SavesMyMoviesMeta)
                        {
                            string fileName = Path.GetFileName(filePath2)!;
                            string directory = selectedActor!.GetMyMoviesDirectory();

                            Log(String.Format(@"Saving {0} Image in ImagesByName\{1} as {2}", person.Name, directory, fileName), MediaScoutMessage.MessageType.Task);
                            if (Directory.Exists(person.MyMoviesFolderPath))
                            {
                                await _imageDownloadHelper.DownloadToFileAsync(selectedPosterXML!.PosterUri!, filePath2!);
                            }
                            else
                            {
                                Log("ImagesByName Location Not Defined", MediaScoutMessage.MessageType.TaskError);
                            }
                        }

                        person.RefreshThumbPath();

                        Log("Done", MediaScoutMessage.MessageType.Task);
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.Error);
                    }
                }
                else if (decision == ImageWindowDecisionbType.LocalPosterSelected)
                {
                    string selectedFilePath = selectedPoster!.PosterUri!;
                    try
                    {
                        File.Copy(selectedFilePath, filePath1!, true);
                        ImageLoader.NotifyFileChanged(filePath1!);

                        person.RefreshThumbPath();
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.Error);
                    }
                }
            });
        }

        public async Task<bool> StartTVShowProcessAsync(DirectoryInfo seriesDirectoryInfo, FileInfo episodeFileInfo, string? showName, int seasonNumber)
        {
            string searchTerm = showName ?? episodeFileInfo.Name.Replace(episodeFileInfo.Extension, "");

            TVShow tvShow = new(seriesDirectoryInfo.FullName, seriesDirectoryInfo.Name, false);
            SearchResultsDecision searchDecision = await _metadataSearchService.SearchForIdAsync(tvShow, false, searchTerm, searchTerm, false, (showName != null) ? Properties.Settings.Default.ForceEnterSearchTerm : true);
            if (searchDecision.Decision == DecisionType.Continue)
            {
                TVShowXML s = await _metadataSearchService.GetTvShowXmlAsync(searchDecision.SelectedID!, searchDecision.SearchTerm);
                _tvScout = _tvScoutFactory.Create(Log);
                _tvScout.TVShowXML = s;
                await _tvScout.ProcessEpisode(seriesDirectoryInfo.FullName, episodeFileInfo, seasonNumber, (showName != null));
                return true;
            }
            return false;
        }
    }
}
