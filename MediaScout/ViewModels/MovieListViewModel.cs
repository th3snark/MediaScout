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
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.Messages;
using MediaScout.Models;
using MediaScout.Models.XML;
using MediaScout.Scouts;
using MediaScout.Services;

namespace MediaScout.ViewModels
{
    public partial class MovieListViewModel : ObservableObject
    {
        // The MyMovies metadata format is switched on in Settings; read live so a change applies to the next operation.
        private static bool SavesMyMoviesMeta => Properties.Settings.Default.SaveMyMoviesMeta;

        private readonly IOperationsEngine _operationsEngine;
        private readonly IMessenger _messenger;
        private readonly IMetadataSearchService _metadataSearchService;
        private readonly IDialogService _dialogService;
        private readonly IMovieScoutFactory _movieScoutFactory;
        private readonly IImagePickerService _imagePickerService;
        private readonly ITMDBMetadataService _tmdbService;
        private readonly ImageDownloadHelper _imageDownloadHelper;
        private readonly IOpenSubtitlesMetadataService _openSubtitlesService;
        private readonly SubtitleDownloadHelper _subtitleDownloadHelper;
        private MovieScout _movieScout = null!;

        // Set at the top of every gated (Strip/Fetch/Process/Change*) command below, from that
        // command's own parameters, and read automatically by Log(...). Safe as a mutable field
        // because OperationsEngine's single-flight gate (see CanRunOperation/TryBeginOperation
        // below) guarantees only one such command runs application-wide at a time.
        private TranscriptContext _context = TranscriptContext.None;

        private readonly List<IRelayCommand> _gatedCommands;

        [ObservableProperty]
        public partial Movie? SelectedMovie { get; set; }

        [ObservableProperty]
        public partial MovieFile? SelectedMovieFile { get; set; }

        // Where each list's selection was, so the window can put it back after the list is rebuilt.
        [ObservableProperty]
        public partial int SelectedMovieIndex { get; set; }

        [ObservableProperty]
        public partial int SelectedMovieFileIndex { get; set; }

        [ObservableProperty]
        public partial MovieDetailView CurrentView { get; set; } = MovieDetailView.List;

        [ObservableProperty]
        public partial ObservableCollection<Movie> Movies { get; set; } = [];

        [ObservableProperty]
        public partial bool IsLoadingMovies { get; set; }

        // Whether either save-format setting is on, i.e. whether Save can actually write anything
        // right now. Detection of previously-collected metadata (Movie.Load()) is unconditional, but
        // editing/saving it should still require a format to write to - see MovieDetailPanel.xaml's
        // IsEnabled bindings on the editable fields and Save button.
        [ObservableProperty]
        public partial bool CanEditMetadata { get; set; } = Properties.Settings.Default.SaveMyMoviesMeta || Properties.Settings.Default.SaveXBMCMeta;

        public DispatchingCollection<ObservableCollection<Movie>, Movie> MoviesView { get; }

        public MovieListViewModel(IOperationsEngine operationsEngine, IMessenger messenger, IMetadataSearchService metadataSearchService,
            IDialogService dialogService, IMovieScoutFactory movieScoutFactory, IImagePickerService imagePickerService,
            ITMDBMetadataService tmdbService, ImageDownloadHelper imageDownloadHelper,
            IOpenSubtitlesMetadataService openSubtitlesService, SubtitleDownloadHelper subtitleDownloadHelper)
        {
            _operationsEngine = operationsEngine;
            _messenger = messenger;
            _metadataSearchService = metadataSearchService;
            _dialogService = dialogService;
            _movieScoutFactory = movieScoutFactory;
            _imagePickerService = imagePickerService;
            _tmdbService = tmdbService;
            _imageDownloadHelper = imageDownloadHelper;
            _openSubtitlesService = openSubtitlesService;
            _subtitleDownloadHelper = subtitleDownloadHelper;
            MoviesView = new DispatchingCollection<ObservableCollection<Movie>, Movie>(Movies, Application.Current.Dispatcher);

            _messenger.Register<MovieListViewModel, SaveFormatSettingsChangedMessage>(this, (r, m) =>
                r.CanEditMetadata = Properties.Settings.Default.SaveMyMoviesMeta || Properties.Settings.Default.SaveXBMCMeta);

            _gatedCommands =
            [
                StripSelectedMovieCommand, StripMultipleMoviesCommand, StripSelectedMovieFileCommand, StripMultipleMovieFilesCommand,
                FetchSelectedMovieCommand, FetchMultipleMoviesCommand,
                ProcessSelectedMovieCommand, ProcessMultipleMoviesCommand, ProcessAllMoviesFromDialogCommand,
                ProcessSelectedMovieFileCommand, ProcessMultipleMovieFilesCommand,
                ChangeMoviePosterCommand, ChangeMovieFilePosterCommand, ChangeMovieBackdropCommand, ChangeMovieFileBackdropCommand,
                ChangeMovieFileBackdropFromFileCommand, FetchSelectedActorThumbCommand, StripSelectedActorThumbCommand, ChangeActorThumbCommand,
                ManageMovieFileSubtitlesCommand, ChangeMovieFileSubtitleCommand,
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
        private async Task ReloadAllMovies()
        {
            if (IsLoadingMovies)
            {
                return;
            }

            IsLoadingMovies = true;
            Movies.Clear();

            _operationsEngine.ShowCancelButtons();

            AsyncOperation thread = new("Loading Movies");
            _operationsEngine.Threads.Add(thread);

            string[] allowedFileTypes = AllowedFileTypes.Parse(Properties.Settings.Default.AllowedFileTypes);

            await Task.Run(() =>
            {
                foreach (string? movieFolder in Properties.Settings.Default.MovieFolders)
                {
                    if (thread.IsCancellationRequested) return;
                    thread.WaitIfPaused();

                    if (Directory.Exists(movieFolder))
                    {
                        DirectoryInfo directoryInfo = new(movieFolder!);
                        try
                        {
                            // Movies may sit directly in the root or be grouped in genre folders beneath it.
                            MovieFolderClassifier.Result found = MovieFolderClassifier.Enumerate(
                                directoryInfo.FullName, allowedFileTypes, () => thread.IsCancellationRequested);
                            _operationsEngine.MaxValue += found.MovieFolders.Count;

                            int num = 0;
                            bool flag = false;

                            foreach (FileInfo fileInfo in directoryInfo.GetFiles())
                            {
                                if (AllowedFileTypes.Contains(allowedFileTypes, fileInfo.Extension))
                                {
                                    flag = true;
                                    num++;
                                }
                            }

                            _operationsEngine.MaxValue += num;

                            if (flag)
                            {
                                Movie movie = new(directoryInfo.FullName, "Unsorted Files", true);
                                Movies.Add(movie);
                            }

                            foreach (string genreFolder in found.UnsortedContainers)
                            {
                                Movies.Add(new Movie(genreFolder, $"Unsorted Files ({Path.GetFileName(genreFolder)})", true));
                            }

                            foreach (string movieFolderPath in found.MovieFolders)
                            {
                                Movie movie = new(movieFolderPath, Path.GetFileName(movieFolderPath), false);
                                Movies.Add(movie);

                                _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                            }
                        }
                        catch (Exception exception)
                        {
                            if (!thread.IsCancellationRequested)
                            {
                                _operationsEngine.SetTaskbarProgressStatus(TaskbarItemProgressState.Error);
                                _dialogService.ShowError(exception.Message);
                            }
                        }
                    }
                }
            });

            _operationsEngine.CompleteOperation(thread, Movies.Count.ToString(), true);
            IsLoadingMovies = false;
        }

        [RelayCommand]
        private void SaveMovie()
        {
            if (SelectedMovie == null)
            {
                return;
            }

            if (SavesMyMoviesMeta)
            {
                SelectedMovie.MovieXML.SaveXML(SelectedMovie.FolderPath!);
            }

            if (Properties.Settings.Default.SaveXBMCMeta)
            {
                SelectedMovie.MovieNFO.Save(SelectedMovie.NFOFile!);
            }

            SelectedMovie.MetadataChanged = false;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripSelectedMovie((Movie Movie, bool DeepStrip) request) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Stripping \"{0}\"", request.Movie.Name),
                thread => StripMovieCoreAsync(request.Movie, request.DeepStrip, thread),
                beforeStart: () =>
                {
                    _context = new TranscriptContext(TranscriptMediaType.Movie, request.Movie.Name, FolderPath: request.Movie.FolderPath);
                    ActivateTranscriptPanel();
                });

        // Shared by StripSelectedMovie (its own thread) and StripMultipleMovies (one thread shared
        // across every movie) - checks cancellation/pause per file so a movie with many files can
        // still be paused/canceled mid-way. Throws OperationCanceledException if canceled partway
        // through - the run was already announced and cleaned up by CancelOperation/AbortAllThreads.
        private async Task StripMovieCoreAsync(Movie movie, bool deepStrip, AsyncOperation thread)
        {
            Log(String.Format("Stripping all of the Metadata for movie \"{0}\"", movie.Name), MediaScoutMessage.MessageType.Task);
            string path;
            string name;

            name = "folder.jpg";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(movie.FolderPath!, "folder", Log); }

            // Strip removes whatever metadata is actually on disk regardless of the current
            // SaveMyMoviesMeta/SaveXBMCMeta settings - those only gate what gets WRITTEN going
            // forward (see Movie.Load()'s equivalent detection-vs-settings split). StripFile/
            // StripDirectory already no-op on a missing target, so checking both formats
            // unconditionally is safe.
            name = "backdrop.jpg";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(movie.FolderPath!, "backdrop", Log); }

            name = "mymovies.xml";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = "fanart.jpg";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);
            if (deepStrip) { StripHelper.StripNumberedVariants(movie.FolderPath!, "fanart", Log); }

            name = "movie.nfo";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = ".actors";
            path = Path.Combine(movie.FolderPath!, name);
            StripHelper.StripDirectory(name, path, Log);

            if (deepStrip) { StripHelper.StripOrphanedFileThumbs(movie.FolderPath!, Log); }

            if (movie.ActorCollection != null)
            {
                for (int i = 0; i < movie.ActorCollection.Count; i++)
                {
                    Person person = movie.ActorCollection[i];
                    StripHelper.StripActorThumb(person, Log);
                    _messenger.Send(new ActorThumbChangedMessage(person));
                }
            }

            if (movie.CrewCollection != null)
            {
                for (int i = 0; i < movie.CrewCollection.Count; i++)
                {
                    Person person = movie.CrewCollection[i];
                    StripHelper.StripActorThumb(person, Log);
                    _messenger.Send(new ActorThumbChangedMessage(person));
                }
            }

            if (movie.MovieFileCollection != null)
            {
                for (int i = 0; i < movie.MovieFileCollection.Count; i++)
                {
                    thread.Cts.Token.ThrowIfCancellationRequested();
                    await thread.WaitIfPausedAsync();

                    StripMovieFileCore(movie.MovieFileCollection[i]);
                }
            }

            _messenger.Send(new MovieChangedMessage(movie, false));
        }

        // Strip: ask first (Ctrl held makes it a Deep Strip), then run the gated command. A No leaves everything alone.
        private bool ConfirmStrip(string message, bool deepStrip) => _dialogService.ConfirmStrip(StripPrompts.WithDeepStrip(message, deepStrip));

        public async Task ConfirmAndStripMovieAsync(Movie movie, bool deepStrip)
        {
            if (ConfirmStrip(StripPrompts.Movie(movie.Name), deepStrip))
            {
                await StripSelectedMovieCommand.ExecuteAsync((movie, deepStrip));
            }
        }

        public async Task ConfirmAndStripMoviesAsync(ObservableCollection<Movie> movies, bool deepStrip, bool isAllItems)
        {
            if (ConfirmStrip(StripPrompts.Movies(isAllItems), deepStrip))
            {
                await StripMultipleMoviesCommand.ExecuteAsync((movies, deepStrip, isAllItems));
            }
        }

        public async Task ConfirmAndStripMovieFileAsync(MovieFile movieFile)
        {
            if (ConfirmStrip(StripPrompts.MovieFile(movieFile.Name), false))
            {
                await StripSelectedMovieFileCommand.ExecuteAsync(movieFile);
            }
        }

        public async Task ConfirmAndStripMovieFilesAsync(Movie movie, ObservableCollection<MovieFile> files, bool isAllItems)
        {
            if (ConfirmStrip(StripPrompts.MovieFiles(movie.Name, isAllItems), false))
            {
                await StripMultipleMovieFilesCommand.ExecuteAsync((files, isAllItems));
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripMultipleMovies((ObservableCollection<Movie> Movies, bool DeepStrip, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Stripping All Movies" : "Stripping Selected Movies",
                request.Movies,
                movie => movie.Name,
                (movie, thread) => StripMovieCoreAsync(movie, request.DeepStrip, thread),
                (text, type) => Log(text, type),
                onItemStart: movie => _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath),
                beforeStart: ActivateTranscriptPanel,
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripSelectedMovieFile(MovieFile movieFile) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Stripping \"{0}\"", movieFile.Name),
                _ =>
                {
                    StripMovieFileCore(movieFile);
                    return Task.CompletedTask;
                },
                beforeStart: () =>
                {
                    _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie!.Name, FolderPath: movieFile.Movie.FolderPath, FileName: movieFile.Name);
                    ActivateTranscriptPanel();
                });

        // Shared by StripSelectedMovieFile, StripMovieCoreAsync's per-file loop, and
        // StripMultipleMovieFiles - a single movie file's worth of file deletes, with no further
        // nesting so it needs no cancellation checks of its own.
        private void StripMovieFileCore(MovieFile movieFile)
        {
            string path;
            string name;

            // Unconditional per StripMovieCoreAsync's comment above - Strip removes whatever's on
            // disk regardless of the current SaveXBMCMeta setting.
            name = $"{movieFile.StrippedFileName}.nfo";
            path = Path.Combine(movieFile.Movie!.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = $"{movieFile.StrippedFileName}.tbn";
            path = Path.Combine(movieFile.Movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            name = String.Format("{0}_fanart.jpg", movieFile.StrippedFileName);
            path = Path.Combine(movieFile.Movie.FolderPath!, name);
            StripHelper.StripFile(name, path, Log);

            _messenger.Send(new MovieFileChangedMessage(movieFile, false));
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task StripMultipleMovieFiles((ObservableCollection<MovieFile> Files, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Stripping All Movie Files" : "Stripping Selected Movie Files",
                request.Files,
                file => file.Name,
                (file, _) =>
                {
                    StripMovieFileCore(file);
                    return Task.CompletedTask;
                },
                (text, type) => Log(text, type),
                onItemStart: file => _context = _context with { FileName = file.Name },
                beforeStart: () =>
                {
                    if (request.Files.Count > 0)
                    {
                        _context = new TranscriptContext(TranscriptMediaType.Movie, request.Files[0].Movie!.Name, FolderPath: request.Files[0].Movie!.FolderPath);
                    }

                    ActivateTranscriptPanel();
                },
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchSelectedMovie(Movie movie) =>
            _operationsEngine.RunSingleAsync(
                String.Format("Fetching \"{0}\"", movie.Name),
                async thread =>
                {
                    DecisionType decisionType = await FetchMovieCoreAsync(movie, false, thread.CurrentItemToken);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new MovieChangedMessage(movie, false));
                    }

                    return decisionType;
                },
                beforeStart: () => _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath));

        private async Task<DecisionType> FetchMovieCoreAsync(Movie movie, bool canUserSkip, CancellationToken cancellationToken = default)
        {
            if (movie.IsUnsortedFileCollection)
            {
                return DecisionType.Skip;
            }

            SearchResultsDecision searchDecision = await _metadataSearchService.SearchForIdAsync(movie, true, movie.Name!, null, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);
            if (searchDecision.Decision == DecisionType.Continue)
            {
                MovieXML selected = await _metadataSearchService.GetMovieXmlAsync(searchDecision.SelectedID!, cancellationToken);

                if (Properties.Settings.Default.SaveXBMCMeta)
                {
                    Log(String.Format("Saving Metadata as {0}", selected.GetNFOFilePath(movie.FolderPath!)), MediaScoutMessage.MessageType.Task);
                    try
                    {
                        selected.SaveNFO(movie.FolderPath!);
                    }
                    catch (Exception ex)
                    {
                        Log(ex.Message, MediaScoutMessage.MessageType.Error);
                    }
                    Log("Done", MediaScoutMessage.MessageType.TaskResult);
                }
                if (SavesMyMoviesMeta)
                {
                    Log(String.Format("Saving Metadata as {0}", selected.GetXMLFilePath(movie.FolderPath!)), MediaScoutMessage.MessageType.Task);
                    try
                    {
                        selected.SaveXML(movie.FolderPath!);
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

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task FetchMultipleMovies((ObservableCollection<Movie> Movies, bool IsAllItems) request) =>
            _operationsEngine.RunBatchAsync(
                request.IsAllItems ? "Fetching All Movies" : "Fetching Selected Movies",
                request.Movies,
                movie => movie.Name,
                async (movie, thread) =>
                {
                    DecisionType decisionType = await FetchMovieCoreAsync(movie, true, thread.CurrentItemToken);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel))
                    {
                        _messenger.Send(new MovieChangedMessage(movie, false));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                onItemStart: movie => _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath),
                beforeStart: ActivateTranscriptPanel);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessSelectedMovie(Movie movie) =>
            movie.IsUnsortedFileCollection
                ? _operationsEngine.RunExclusiveAsync(() => ProcessMultipleMovieFilesCoreAsync(movie.MovieFileCollection!))
                : _operationsEngine.RunSingleAsync(
                    "Processing \"" + movie.Name + "\"",
                    async thread =>
                    {
                        DecisionType decisionType = await ProcessMovieCoreAsync(movie, null, null, false, thread);
                        if (decisionType != DecisionType.Cancel)
                        {
                            _messenger.Send(new MovieChangedMessage(movie, movie.IsDeleted));
                        }

                        return decisionType;
                    },
                    beforeStart: () =>
                    {
                        _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath);
                        ActivateTranscriptPanel();
                        _movieScout = _movieScoutFactory.Create(Log);
                    });

        private async Task<DecisionType> ProcessMovieCoreAsync(Movie movie, string? title, string? year, bool canUserSkip, AsyncOperation? thread = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            Log(String.Format("Processing Movie \"{0}\"", movie.Name), MediaScoutMessage.MessageType.Task);

            SearchResultsDecision searchResultsDecision = await _metadataSearchService.SearchForIdAsync(movie, true, movie.Name!, null, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);
            if (searchResultsDecision.Decision == DecisionType.Continue)
            {
                MovieXML? selectedMovieXML = null;
                try
                {
                    selectedMovieXML = await _metadataSearchService.GetMovieXmlAsync(searchResultsDecision.SelectedID!, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.Error);
                }

                if (selectedMovieXML != null)
                {
                    if (selectedMovieXML.AlternativeTitles.Count > 0)
                    {
                        searchResultsDecision.SelectedHasMultipleTitles = true;
                    }

                    if (!Properties.Settings.Default.AutoSelectMovieTitle && title == null && searchResultsDecision.SelectedHasMultipleTitles)
                    {
                        title = _dialogService.ShowTitleSelection(selectedMovieXML);
                    }

                    if (title != null)
                    {
                        selectedMovieXML.Title = title;
                    }

                    if (year != null)
                    {
                        selectedMovieXML.Year = year;
                    }

                    _movieScout.MovieXML = selectedMovieXML;

                    await _movieScout.ProcessMovieDirectory(movie.FolderPath!, thread, name => ApplyRenameAndNotify(movie, name));
                }
            }

            return searchResultsDecision.Decision;
        }

        // Applies the (possibly "d:"-merged) directory-name outcome of a Process run onto the
        // UI-bound Movie and, for the normal (non-merge) case, reloads its metadata in place -
        // invoked as soon as metadata is saved to disk (see MovieScout.ProcessMovieDirectory's
        // onMetadataSaved callback) so the Detail panel doesn't stay on "Not Processed" until
        // every poster/backdrop/actor/crew image has also finished downloading.
        //
        // Deliberately calls movie.Load() directly rather than sending a MovieChangedMessage:
        // that message triggers MainWindow's RebuildMovie, which discards this Movie instance and
        // swaps in a brand-new one - firing it here (in addition to the existing end-of-run send
        // in ProcessSelectedMovie/ProcessMultipleMovies) left two different Movie instances in
        // play, and the final send's RebuildMovie(movie, ...) call then failed with an
        // ArgumentOutOfRangeException because the original `movie` reference it still held was no
        // longer in _movieObservableCollection. Reloading in place also means the same
        // ImageUserControls stay alive for the rest of the run, so their existing live-reload
        // mechanism (ImageFileChangedMessage -> ImageLoader -> ImageUserControl.Reload) can
        // actually pick up each poster/backdrop/actor/crew image as it's saved afterward - a swap
        // partway through was discarding and recreating those controls, which is why images
        // weren't appearing progressively before this fix either.
        private void ApplyRenameAndNotify(Movie movie, string? name)
        {
            if (name == null)
            {
                return;
            }

            if (name.Substring(0, 2) != "d:")
            {
                string oldPath = movie.FolderPath!;
                movie.Name = name;
                movie.FolderPath = Path.Combine(new DirectoryInfo(movie.FolderPath!).Parent!.FullName, name);
                movie.FolderName = name;
                SessionActivityStore.Current.Move(oldPath, movie.FolderPath); // the session badges follow the folder
                movie.Load();

                // Load() doesn't refresh the poster/backdrop images (those are wired up
                // imperatively in MainWindow's UpdateMoviePoster, normally only reached via
                // ListView selection or a manual Change Poster/Backdrop pick) - reuse the same
                // MovieImageChangedMessage those flows already send so SourcePath gets pointed at
                // the eventual destination now, before the file exists, enabling the live-reload
                // fix in Movie.ResolveImagePath/ImageUserControl to pick it up once it's saved.
                _messenger.Send(new MovieImageChangedMessage(movie, MoviePosterType.Poster));
                _messenger.Send(new MovieImageChangedMessage(movie, MoviePosterType.Backdrop));
            }
            else
            {
                string mergedFolderName = name.Substring(2);
                string mergedFolderPath = Path.Combine(new DirectoryInfo(movie.FolderPath!).Parent!.FullName, mergedFolderName);
                movie.IsDeleted = true;
                SessionActivityStore.Current.Move(movie.FolderPath, mergedFolderPath);
                RefreshOrAddMovie(mergedFolderPath, mergedFolderName);
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessMultipleMovies(ObservableCollection<Movie> movies) =>
            _operationsEngine.RunBatchAsync(
                "Processing Movies",
                movies,
                movie => movie.Name,
                async (movie, thread) =>
                {
                    if (movie.IsUnsortedFileCollection)
                    {
                        await ProcessMultipleMovieFilesCoreAsync(movie.MovieFileCollection!);
                        return DecisionType.Continue;
                    }

                    DecisionType decisionType = await ProcessMovieCoreAsync(movie, null, null, true, thread);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel))
                    {
                        _messenger.Send(new MovieChangedMessage(movie, movie.IsDeleted));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                onItemStart: movie => _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath),
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _movieScout = _movieScoutFactory.Create(Log);
                },
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessAllMoviesFromDialog(ObservableCollection<MoviesSearch> movieSearchList) =>
            _operationsEngine.RunBatchAsync(
                "Processing All Movies",
                movieSearchList,
                moviesSearch => moviesSearch.Movie.Name,
                async (moviesSearch, thread) =>
                {
                    if (moviesSearch.Skip)
                    {
                        return DecisionType.Skip;
                    }

                    moviesSearch.Movie.ID = moviesSearch.SelectedMovieXML!.ID;
                    await ProcessMovieCoreAsync(moviesSearch.Movie, moviesSearch.SelectedMovieXML.Title, moviesSearch.SelectedMovieXML.Year, false, thread);
                    _messenger.Send(new MovieChangedMessage(moviesSearch.Movie, moviesSearch.Movie.IsDeleted));
                    return DecisionType.Continue;
                },
                (text, type) => Log(text, type),
                onItemStart: moviesSearch => _context = new TranscriptContext(TranscriptMediaType.Movie, moviesSearch.Movie.Name, FolderPath: moviesSearch.Movie.FolderPath),
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _movieScout = _movieScoutFactory.Create(Log);
                },
                reportProgress: true);

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessSelectedMovieFile(MovieFile movieFile) =>
            _operationsEngine.RunSingleAsync(
                "Processing \"" + movieFile.Name + "\"",
                async thread =>
                {
                    Movie movie = movieFile.Movie!;
                    DecisionType decisionType = await ProcessMovieFileCoreAsync(movieFile, false, thread);
                    if (decisionType != DecisionType.Cancel)
                    {
                        _messenger.Send(new MovieFileChangedMessage(movieFile, movieFile.IsDeleted));
                        if (movie.IsUnsortedFileCollection && movie.MovieFileCollection!.Count == 0)
                        {
                            _messenger.Send(new MovieChangedMessage(movie, true));
                        }
                    }

                    return decisionType;
                },
                beforeStart: () =>
                {
                    _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie!.Name, FolderPath: movieFile.Movie.FolderPath, FileName: movieFile.Name);
                    ActivateTranscriptPanel();
                    _movieScout = _movieScoutFactory.Create(Log);
                });

        // Resolves the movie-level MovieXML (including the alternative-titles prompt, when
        // applicable) via a metadata search - shared by ProcessMovieFileCoreAsync's per-file
        // fallback and ProcessMultipleMovieFilesCoreAsync's once-per-batch resolution, so both paths
        // agree on exactly how a movie gets matched. Mirrors
        // TVShowListViewModel.ResolveTVShowXmlAsync.
        private async Task<(DecisionType Decision, MovieXML? XML)> ResolveMovieXmlAsync(Movie movie, string searchObjectName, string? searchTerm, bool canUserSkip, CancellationToken cancellationToken = default)
        {
            SearchResultsDecision searchResultsDecision = await _metadataSearchService.SearchForIdAsync(movie, true, searchObjectName, searchTerm, canUserSkip, Properties.Settings.Default.ForceEnterSearchTerm, cancellationToken);

            MovieXML? selectedMovieXML = null;
            if (searchResultsDecision.Decision == DecisionType.Continue)
            {
                try
                {
                    selectedMovieXML = await _metadataSearchService.GetMovieXmlAsync(searchResultsDecision.SelectedID!, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.Error);
                }

                if (selectedMovieXML != null)
                {
                    if (selectedMovieXML.AlternativeTitles.Count > 0)
                    {
                        searchResultsDecision.SelectedHasMultipleTitles = true;
                    }

                    if (!Properties.Settings.Default.AutoSelectMovieTitle && searchResultsDecision.SelectedHasMultipleTitles)
                    {
                        selectedMovieXML.Title = _dialogService.ShowTitleSelection(selectedMovieXML);
                    }
                }
            }

            return (searchResultsDecision.Decision, selectedMovieXML);
        }

        // preResolvedMovieXML lets a batch caller (ProcessMultipleMovieFilesCoreAsync) resolve the
        // movie once and reuse it for every file, instead of this method re-running
        // ResolveMovieXmlAsync - and its user-facing prompt - for every single file of a movie
        // that's obviously already known. Left null, this falls back to resolving per-file, which is
        // still correct (and necessary) for the genuinely-unsorted root bucket, where each file can
        // be a different movie.
        private async Task<DecisionType> ProcessMovieFileCoreAsync(MovieFile movieFile, bool canUserSkip, AsyncOperation? thread = null, MovieXML? preResolvedMovieXML = null)
        {
            CancellationToken cancellationToken = thread?.CurrentItemToken ?? default;
            Movie movie = movieFile.Movie!;
            Log(String.Format("Processing File \"{0}\"", movieFile.Name), MediaScoutMessage.MessageType.Task);

            DecisionType decisionType;
            MovieXML? selectedMovieXML;
            if (preResolvedMovieXML != null)
            {
                decisionType = DecisionType.Continue;
                selectedMovieXML = preResolvedMovieXML;
            }
            else
            {
                string? searchTerm = movie.IsUnsortedFileCollection ? movie.GetSearchTerm(movieFile.StrippedFileName) : null;
                string? searchObjectName = movie.IsUnsortedFileCollection ? movieFile.Name : movie.Name;
                (decisionType, selectedMovieXML) = await ResolveMovieXmlAsync(movie, searchObjectName!, searchTerm, canUserSkip, cancellationToken);
            }

            if (decisionType == DecisionType.Continue && selectedMovieXML != null)
            {
                _movieScout.MovieXML = selectedMovieXML;

                string? name = await _movieScout.ProcessMovieFile(movie.FolderPath!, new FileInfo(movieFile.FilePath!), !movie.IsUnsortedFileCollection, thread);
                if (name != null)
                {
                    if (movie.IsUnsortedFileCollection)
                    {
                        movieFile.IsDeleted = true;
                        RefreshOrAddMovie(Path.Combine(movie.FolderPath!, name), name);
                    }
                    else
                    {
                        movieFile.Name = name;
                        movieFile.FilePath = Path.Combine(movie.FolderPath!, name);
                    }
                }
            }

            return decisionType;
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ProcessMultipleMovieFiles((ObservableCollection<MovieFile> MovieFiles, bool IsAllItems) request) =>
            _operationsEngine.RunExclusiveAsync(() => ProcessMultipleMovieFilesCoreAsync(request.MovieFiles, request.IsAllItems));

        // Split out from the ProcessMultipleMovieFiles [RelayCommand] so ProcessSelectedMovie/
        // ProcessMultipleMovies can delegate to it directly for a movie's unsorted-file collection
        // without re-entering TryBeginOperation - the single-flight gate would otherwise reject a
        // nested call while the outer command is already holding it. isAllItems defaults to false
        // since those internal callers process one movie's own file set, not an All-vs-Selected
        // batch of files.
        private Task ProcessMultipleMovieFilesCoreAsync(ObservableCollection<MovieFile> movieFiles, bool isAllItems = false)
        {
            // Resolve the movie once for the whole batch instead of once per file - every file
            // here belongs to the same already-known movie. Only the root "unsorted" bucket
            // (where each file can be a *different* movie) still needs independent per-file
            // resolution, so that case is left alone (batchMovieXML stays null and each file
            // falls back to resolving itself). Mirrors the same fix on the TV side
            // (TVShowListViewModel.ProcessMultipleEpisodesCoreAsync).
            MovieXML? batchMovieXML = null;

            // Read before any file is processed: an unsorted bucket empties as its files move into their own folders.
            Movie? movie = movieFiles.Count > 0 ? movieFiles[0].Movie : null;

            return _operationsEngine.RunBatchWithinOperationAsync(
                isAllItems ? "Processing All Movie Files" : "Processing Selected Movie Files",
                movieFiles,
                movieFile => movieFile.Name,
                async (movieFile, thread) =>
                {
                    DecisionType decisionType = await ProcessMovieFileCoreAsync(movieFile, true, thread, batchMovieXML);
                    if (decisionType is not (DecisionType.Skip or DecisionType.Cancel))
                    {
                        _messenger.Send(new MovieFileChangedMessage(movieFile, movieFile.IsDeleted));
                    }

                    return decisionType;
                },
                (text, type) => Log(text, type),
                onItemStart: movieFile => _context = _context with { FileName = movieFile.Name },
                beforeStart: () =>
                {
                    ActivateTranscriptPanel();
                    _movieScout = _movieScoutFactory.Create(Log);

                    _context = new TranscriptContext(TranscriptMediaType.Movie, movie!.Name, FolderPath: movie.FolderPath);
                },
                reportProgress: true,
                prepare: async thread =>
                {
                    if (movie!.IsUnsortedFileCollection)
                    {
                        return DecisionType.Continue;
                    }

                    (DecisionType movieDecision, MovieXML? movieXML) = await ResolveMovieXmlAsync(movie, movie.Name!, null, true, thread.CurrentItemToken);
                    if (movieDecision != DecisionType.Continue || movieXML == null)
                    {
                        if (movieDecision == DecisionType.Cancel)
                        {
                            return DecisionType.Cancel;
                        }

                        Log(String.Format("Skipped \"{0}\" - {1} item(s)", movie.Name, movieFiles.Count), MediaScoutMessage.MessageType.Warning);
                        return DecisionType.Skip;
                    }

                    batchMovieXML = movieXML;
                    return DecisionType.Continue;
                },
                afterItems: () =>
                {
                    foreach (MovieFile deleted in movieFiles.Where(f => f.IsDeleted).ToList())
                    {
                        _messenger.Send(new MovieFileChangedMessage(deleted, true));
                    }

                    if (movie!.IsUnsortedFileCollection && movie.MovieFileCollection!.Count == 0)
                    {
                        _messenger.Send(new MovieChangedMessage(movie, true));
                    }
                },
                emptyMessage: "Nothing to process");
        }

        private void RefreshOrAddMovie(string folderPath, string folderName)
        {
            Movie? existing = Movies.FirstOrDefault(m =>
                !m.IsUnsortedFileCollection && string.Equals(m.FolderPath, folderPath, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _messenger.Send(new MovieChangedMessage(existing, false));
            }
            else if (Directory.Exists(folderPath))
            {
                Movies.Add(new Movie(folderPath, folderName, false));
            }
        }

        private void ActivateTranscriptPanel() => _messenger.Send(new ActivateTranscriptPanelMessage());

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeMoviePoster(Movie movie) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeMoviePosterAsync(movie, null));

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeMovieFilePoster(MovieFile movieFile) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeMoviePosterAsync(movieFile.Movie!, movieFile));

        private async Task ChangeMoviePosterAsync(Movie movie, MovieFile? movieFile)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath, FileName: movieFile?.Name);

            string filePath = movieFile == null
                ? Path.Combine(movie.FolderPath!, "folder.jpg")
                : Path.Combine(movie.FolderPath!, $"{movieFile.StrippedFileName}.tbn");

            string? id = movie.ID;
            if (id == null)
            {
                if (movieFile != null)
                {
                    movie.Name = movieFile.StrippedFileName;
                    id = (await _metadataSearchService.SearchForIdAsync(movie, true, movieFile.StrippedFileName!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;
                }
                else
                {
                    id = (await _metadataSearchService.SearchForIdAsync(movie, true, movie.Name!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;
                }
            }

            if (id != null)
            {
                await _imagePickerService.ShowPosterDialogAsync(movie, id, true, null, filePath, movieFile);
            }
        }

        [RelayCommand]
        private void RemoveMoviePoster(Movie movie)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath);
            string filePath = Path.Combine(movie.FolderPath!, "folder.jpg");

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
                _messenger.Send(new MovieImageChangedMessage(movie, MoviePosterType.Poster));
            }
        }

        [RelayCommand]
        private void RemoveMovieFilePoster(MovieFile movieFile)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie!.Name, FolderPath: movieFile.Movie.FolderPath, FileName: movieFile.Name);
            string filePath = Path.Combine(movieFile.Movie.FolderPath!, $"{movieFile.StrippedFileName}.tbn");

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
                _messenger.Send(new MovieFileImageChangedMessage(movieFile, MoviePosterType.FilePoster));
            }
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeMovieFileBackdropFromFile(MovieFile movieFile)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie!.Name, FolderPath: movieFile.Movie.FolderPath, FileName: movieFile.Name);

                double positionPercent = Random.Shared.Next(5, 50) / 100.0;
                string fileName = String.Format("{0}_fanart.jpg", movieFile.StrippedFileName);
                string thumbFilePath = Path.Combine(movieFile.Movie.FolderPath!, fileName);

                if (!FFmpegProvisioningHelper.IsProvisioned())
                {
                    Log("Downloading FFmpeg (one-time setup)", MediaScoutMessage.MessageType.Task);
                }

                Log(String.Format("Saving Backdrop as {0}", fileName), MediaScoutMessage.MessageType.Task);
                try
                {
                    if (await VideoFileHelper.SaveThumbAsync(movieFile.FilePath!, thumbFilePath, positionPercent))
                    {
                        ImageLoader.NotifyFileChanged(thumbFilePath);
                        Log("Done", MediaScoutMessage.MessageType.Task);

                        _messenger.Send(new MovieFileImageChangedMessage(movieFile, MoviePosterType.FileBackdrop));
                    }
                    else
                    {
                        Log("Unable to extract a thumbnail from this file", MediaScoutMessage.MessageType.TaskError);
                    }
                }
                catch (Exception ex)
                {
                    Log(ex.Message, MediaScoutMessage.MessageType.Error);
                }
            });
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeMovieBackdrop(Movie movie) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeMovieBackdropAsync(movie, null));

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private Task ChangeMovieFileBackdrop(MovieFile movieFile) =>
            _operationsEngine.RunExclusiveAsync(() => ChangeMovieBackdropAsync(movieFile.Movie!, movieFile));

        private async Task ChangeMovieBackdropAsync(Movie movie, MovieFile? movieFile)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath, FileName: movieFile?.Name);

            // filePath1 is the shared, movie-level "MyMovies" backdrop - MovieFile has no per-file
            // equivalent of it (ResolveImagePath(FileBackdrop) only ever looks for the XBMC-style
            // {StrippedFileName}_fanart.jpg below), so a file-level change must leave it alone
            // rather than silently overwriting the movie's Gallery backdrop with this one file's pick.
            string? filePath1 = movieFile == null
                ? Path.Combine(movie.FolderPath!, "backdrop.jpg")
                : null;
            string filePath2 = movieFile == null
                ? Path.Combine(movie.FolderPath!, "fanart.jpg")
                : Path.Combine(movie.FolderPath!, String.Format("{0}_fanart.jpg", movieFile.StrippedFileName));

            string? id = movie.ID;
            if (id == null)
            {
                id = (await _metadataSearchService.SearchForIdAsync(movie, true, movie.Name!, null, false, Properties.Settings.Default.ForceEnterSearchTerm)).SelectedID;
            }

            if (id != null)
            {
                await _imagePickerService.ShowBackdropDialogAsync(movie, id, true, null, filePath1, filePath2, movieFile);
            }
        }

        [RelayCommand]
        private void RemoveMovieBackdrop(Movie movie)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: movie.FolderPath);
            string filePath1 = Path.Combine(movie.FolderPath!, "backdrop.jpg");
            string filePath2 = Path.Combine(movie.FolderPath!, "fanart.jpg");

            try
            {
                if (File.Exists(filePath1))
                {
                    FileSystemHelper.DeleteFile(filePath1, sendToRecycleBin: true);
                }

                if (File.Exists(filePath2))
                {
                    FileSystemHelper.DeleteFile(filePath2, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(filePath1);
                ImageLoader.NotifyFileChanged(filePath2);
                Log("Backdrop Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                _messenger.Send(new MovieImageChangedMessage(movie, MoviePosterType.Backdrop));
            }
        }

        [RelayCommand]
        private void RemoveMovieFileBackdrop(MovieFile movieFile)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie!.Name, FolderPath: movieFile.Movie.FolderPath, FileName: movieFile.Name);
            string filePath = Path.Combine(movieFile.Movie.FolderPath!, String.Format("{0}_fanart.jpg", movieFile.StrippedFileName));

            try
            {
                if (File.Exists(filePath))
                {
                    FileSystemHelper.DeleteFile(filePath, sendToRecycleBin: true);
                }

                ImageLoader.NotifyFileChanged(filePath);
                Log("Backdrop Removed", MediaScoutMessage.MessageType.Task);
            }
            catch (Exception ex)
            {
                Log(String.Format("Unable to Remove Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
            }
            finally
            {
                _messenger.Send(new MovieFileImageChangedMessage(movieFile, MoviePosterType.FileBackdrop));
            }
        }

        #region Movie File Subtitles

        // Gated like Change Poster/Backdrop (a modal dialog, not an instant action) rather than
        // Remove Backdrop's ungated shape - SubtitleManagementDialog itself deletes/refetches files,
        // so it shouldn't be able to overlap with a batch Fetch/Process/Strip touching the same movie.
        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private void ManageMovieFileSubtitles(MovieFile movieFile)
        {
            _operationsEngine.RunExclusive(() =>
            {
                _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie?.Name ?? movieFile.Name, FolderPath: movieFile.Movie?.FolderPath, FileName: movieFile.Name);

                SubtitleStorageLocation storageLocation = SubtitleSidecarHelper.ParseStorageLocation(Properties.Settings.Default.SubtitleStorageLocation);
                string sidecarDirectory = SubtitleSidecarHelper.ResolveSidecarDirectory(
                    Path.GetDirectoryName(movieFile.FilePath)!,
                    storageLocation,
                    Properties.Settings.Default.CustomSubtitleFolder);

                _dialogService.ShowSubtitleManagement(
                    _context,
                    movieFile.FilePath!,
                    sidecarDirectory,
                    Properties.Settings.Default.AllowedSubtitles.Split(';'),
                    SubtitleSidecarHelper.IsUsingCustomFolder(storageLocation, Properties.Settings.Default.CustomSubtitleFolder));
            });
        }

        // Mirrors ChangeMoviePosterAsync's shape (search -> show a picker -> download the choice)
        // rather than MovieScout's silent auto-select path - this is the manual counterpart
        // SubtitleManagementDialog's own doc comment says doesn't exist yet ("no standalone fetch this
        // one file now capability").
        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeMovieFileSubtitle(MovieFile movieFile)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                // A cancellable operation of its own, so the cancel bar can stop the search and the download.
                _operationsEngine.ShowCancelButtons();
                AsyncOperation thread = new("Searching for Subtitles");
                _operationsEngine.Threads.Add(thread);
                try
                {
                    await ChangeMovieFileSubtitleCoreAsync(movieFile, thread.Cts.Token);
                    _operationsEngine.CompleteOperation(thread, "Done", true);
                }
                catch (Exception ex)
                {
                    _operationsEngine.ReportOperationException(thread, ex);
                }
            });
        }

        private async Task ChangeMovieFileSubtitleCoreAsync(MovieFile movieFile, CancellationToken cancellationToken)
        {
            _context = new TranscriptContext(TranscriptMediaType.Movie, movieFile.Movie?.Name ?? movieFile.Name, FolderPath: movieFile.Movie?.FolderPath, FileName: movieFile.Name);

            MovieXML movieXml = movieFile.Movie!.MovieXML;
            if (string.IsNullOrEmpty(movieXml.IMDBID) && string.IsNullOrEmpty(movieXml.ID))
            {
                Log("No IMDb/TMDb ID to search by - Fetch or Process this movie first", MediaScoutMessage.MessageType.TaskWarning);
                return;
            }

            string? movieHash;
            try
            {
                movieHash = await OpenSubtitlesHasher.ComputeHashAsync(movieFile.FilePath!);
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
                response = await _openSubtitlesService.SearchSubtitlesAsync(SubtitleSearchQueryHelper.BuildForMovie(movieXml, movieHash, languages), cancellationToken);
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
                Path.GetDirectoryName(movieFile.FilePath)!,
                storageLocation,
                Properties.Settings.Default.CustomSubtitleFolder);

            bool downloaded = await _subtitleDownloadHelper.DownloadCandidateAsync(
               selected, selected.Attributes.Language ?? "und", SubtitleSelectionHelper.DeriveVariant(selected.Attributes),
               Path.GetFileNameWithoutExtension(movieFile.FilePath!), sidecarDirectory, movieFile.FilePath!,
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
                _context = new TranscriptContext(TranscriptMediaType.Movie, person.Movie!.Name, FolderPath: person.Movie.FolderPath);
                _operationsEngine.ShowCancelButtons();

                AsyncOperation thread = new(String.Format("Fetching \"{0}\"", person.Name));
                _operationsEngine.Threads.Add(thread);

                System.Collections.Generic.List<PersonXML> personXMLList;
                try
                {
                    var credits = await _tmdbService.GetMovieCreditsAsync(int.Parse(person.Movie!.ID!), LanguageHelper.GetLanguageAbbreviation(), thread.Cts.Token);
                    personXMLList = credits.ToPersonList();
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

                                person.Movie!.LoadActorsThumb(person);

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
                _context = new TranscriptContext(TranscriptMediaType.Movie, person.Movie!.Name, FolderPath: person.Movie.FolderPath);
                StripHelper.StripActorThumb(person, Log);
                _messenger.Send(new ActorThumbChangedMessage(person));
            });
        }

        [RelayCommand(CanExecute = nameof(CanRunOperation))]
        private async Task ChangeActorThumb(Person person)
        {
            await _operationsEngine.RunExclusiveAsync(async () =>
            {
                _context = new TranscriptContext(TranscriptMediaType.Movie, person.Movie!.Name, FolderPath: person.Movie.FolderPath);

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
                    _dialogService.ShowChangePersonImageDialog(person.Movie!.ID!, person.Name, null, true);

                if (decision == ImageWindowDecisionbType.DownloadAll)
                {
                    _operationsEngine.ShowCancelButtons();

                    AsyncOperation thread = new(String.Format("{0} Image", person.Name));
                    _operationsEngine.Threads.Add(thread);

                    try
                    {
                        var personImages = await _tmdbService.GetPersonImagesAsync(int.Parse(selectedActor!.ID!));
                        PosterXML[] posterArray = personImages.ToPersonImageList().ToArray();

                        _operationsEngine.MaxValue += posterArray.Length;
                        foreach (PosterXML posterXML in posterArray)
                        {
                            if (thread.IsCancellationRequested) { break; }
                            await thread.WaitIfPausedAsync();

                            try
                            {
                                if (Properties.Settings.Default.SaveXBMCMeta)
                                {
                                    string directory = selectedActor!.GetXBMCDirectory();
                                    string fileName = Path.GetFileName(filePath1)!;

                                    Log(String.Format("Saving {0} Image in {1} as {2}", person.Name, directory, fileName), MediaScoutMessage.MessageType.Task);
                                    await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, filePath1!, thread.Cts.Token);
                                }

                                if (SavesMyMoviesMeta)
                                {
                                    string directory = selectedActor!.GetMyMoviesDirectory();
                                    string fileName = Path.GetFileName(filePath2)!;

                                    Log(String.Format(@"Saving {0} Image in ImagesByName\{1} as {2}", person.Name, directory, fileName), MediaScoutMessage.MessageType.Task);
                                    if (Directory.Exists(person.MyMoviesFolderPath))
                                    {
                                        await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, filePath1!, thread.Cts.Token);
                                    }
                                    else
                                    {
                                        Log("ImagesByName Location Not Defined", MediaScoutMessage.MessageType.TaskError);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                Log(String.Format("Unable to Change Image: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                            }

                            _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                        }

                        _operationsEngine.CompleteOperation(thread, "All Images Downloaded", true);
                    }
                    catch (Exception ex)
                    {
                        _operationsEngine.ReportOperationException(thread, ex);
                    }
                }
                else if (decision == ImageWindowDecisionbType.PosterSelected)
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

        public async Task<bool> StartMovieProcessAsync(DirectoryInfo movieDirectoryInfo, FileInfo? movieFileInfo, string? movieName)
        {
            Movie movie = movieFileInfo == null
                ? new Movie(movieDirectoryInfo.FullName, movieDirectoryInfo.Name, false)
                : new Movie(movieDirectoryInfo.FullName, movieDirectoryInfo.Name, movieFileInfo);

            string? searchTerm = (movieFileInfo == null) ? null : (movieName != null) ? movie.GetSearchTerm() : movie.MovieFileCollection![0].GetSearchTerm();

            SearchResultsDecision searchDecision = await _metadataSearchService.SearchForIdAsync(movie, true, searchTerm!, searchTerm, false, Properties.Settings.Default.ForceEnterSearchTerm);
            if (searchDecision.Decision == DecisionType.Continue)
            {
                MovieXML movieXML = await _metadataSearchService.GetMovieXmlAsync(searchDecision.SelectedID!);
                _movieScout = _movieScoutFactory.Create(Log);
                _movieScout.MovieXML = movieXML;
                if (movieFileInfo != null)
                {
                    await _movieScout.ProcessMovieFile(movieDirectoryInfo.FullName, movieFileInfo, (movieName != null));
                }
                else
                {
                    await _movieScout.ProcessMovieDirectory(movieDirectoryInfo.FullName);
                }

                return true;
            }

            return false;
        }
    }
}
