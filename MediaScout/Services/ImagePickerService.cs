using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Enums;
using MediaScout.GUITypes;
using MediaScout.Helpers;
using MediaScout.Messages;
using MediaScout.Models;
using MediaScout.Models.XML;

namespace MediaScout.Services
{
    public class ImagePickerService : IImagePickerService
    {
        private readonly IPosterListService _posterListService;
        private readonly IDialogService _dialogService;
        private readonly IOperationsEngine _operationsEngine;
        private readonly IMessenger _messenger;
        private readonly ImageDownloadHelper _imageDownloadHelper;

        // Set at the top of each public entry point below, from that method's own parameters, and
        // read automatically by Log(...) - safe as a mutable field only because OperationsEngine's
        // single-flight gate guarantees at most one Process/Fetch/Strip/Change-* operation runs
        // application-wide at a time, even though this service is a DI singleton shared by both the
        // Movie and TV Show ViewModels.
        private TranscriptContext _context = TranscriptContext.None;

        public ImagePickerService(IPosterListService posterListService, IDialogService dialogService,
            IOperationsEngine operationsEngine, IMessenger messenger, ImageDownloadHelper imageDownloadHelper)
        {
            _posterListService = posterListService;
            _dialogService = dialogService;
            _operationsEngine = operationsEngine;
            _messenger = messenger;
            _imageDownloadHelper = imageDownloadHelper;
        }

        private void Log(string text, MediaScoutMessage.MessageType type) =>
            _messenger.Send(new TranscriptLineMessage(text, type, _context));

        public Task<PosterXML[]?> GetMoviePosterArrayAsync(string movieId, bool backdrop, CancellationToken cancellationToken = default) =>
            _posterListService.GetMoviePostersAsync(movieId, backdrop, cancellationToken);

        public Task<PosterXML[]?> GetTvPosterArrayAsync(string tvId, Season? season, bool backdrop, CancellationToken cancellationToken = default) =>
            _posterListService.GetTvPostersAsync(tvId, season?.GetNumber() ?? -1, backdrop, cancellationToken);

        public Task<PosterXML[]?> GetTvBannerArrayAsync(string tvId, Season? season, CancellationToken cancellationToken = default) =>
            _posterListService.GetTvBannersAsync(tvId, season?.GetNumber() ?? -1, cancellationToken);

        public async Task ShowPosterDialogAsync(object item, string id, bool isMovie, Season? season, string filePath, MovieFile? movieFile = null)
        {
            Movie? movie = null;
            TVShow? tvShow = null;
            int seasonNumber = -1;

            string? folderPath;
            if (isMovie)
            {
                movie = item as Movie;
                folderPath = movie!.FolderPath!;
                _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: folderPath, FileName: movieFile?.Name);
            }
            else
            {
                tvShow = item as TVShow;
                if (season != null)
                {
                    folderPath = season.FolderPath!;
                    seasonNumber = season.GetNumber();
                }
                else
                {
                    folderPath = tvShow!.FolderPath!;
                }
                _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow!.Name, Season: season != null ? seasonNumber : null, SeasonTitle: season?.Name, FolderPath: folderPath);
            }

            var (decision, selectedPosterXML, selectedPoster) = _dialogService.ShowChangeImageDialog(folderPath, id, isMovie, seasonNumber, true);

            if (decision == ImageWindowDecisionbType.DownloadAll)
            {
                _operationsEngine.ShowCancelButtons();

                AsyncOperation thread = new(String.Format("{0} Poster", isMovie ? movie!.Name : tvShow!.Name));
                _operationsEngine.Threads.Add(thread);

                try
                {
                    PosterXML[]? posterArray = isMovie
                       ? await GetMoviePosterArrayAsync(id, false)
                       : await GetTvPosterArrayAsync(id, season, false);

                    _operationsEngine.MaxValue += posterArray?.Length ?? 0;
                    int i = 0;
                    if (posterArray != null)
                    {
                        foreach (PosterXML posterXML in posterArray)
                        {
                            if (thread.IsCancellationRequested) { break; }
                            await thread.WaitIfPausedAsync();

                            try
                            {
                                string posterDirectory = Path.GetDirectoryName(filePath)!;
                                string posterFileName = String.Format("{0}{1}{2}", Path.GetFileNameWithoutExtension(filePath), i, Path.GetExtension(filePath));
                                string posterFile = Path.Combine(posterDirectory, posterFileName);

                                Log(String.Format("Saving Poster as {0}", posterFileName), MediaScoutMessage.MessageType.Task);
                                await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, posterFile, thread.Cts.Token);
                            }
                            catch (Exception ex)
                            {
                                Log(String.Format("Unable to Change Poster: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                            }

                            i++;
                            _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                        }
                    }

                    _operationsEngine.CompleteOperation(thread, "All Posters Downloaded", true);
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
                    string fileName = Path.GetFileName(filePath);
                    Log(String.Format("Saving Poster as {0}", fileName), MediaScoutMessage.MessageType.Task);
                    await _imageDownloadHelper.DownloadToFileAsync(selectedPosterXML!.PosterUri!, filePath);

                    SendPosterChanged(isMovie, movie, tvShow, season, MoviePosterType.Poster, TVShowPosterType.Poster, TVShowPosterType.SeasonPoster, movieFile, MoviePosterType.FilePoster);

                    Log("Done", MediaScoutMessage.MessageType.Task);
                }
                catch (Exception ex)
                {
                    Log(String.Format("Unable to Change Poster: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                }
            }
            else if (decision == ImageWindowDecisionbType.LocalPosterSelected)
            {
                try
                {
                    string selectedFilePath = selectedPoster!.PosterUri!;

                    File.Copy(selectedFilePath, filePath, true);
                    ImageLoader.NotifyFileChanged(filePath);

                    SendPosterChanged(isMovie, movie, tvShow, season, MoviePosterType.Poster, TVShowPosterType.Poster, TVShowPosterType.SeasonPoster, movieFile, MoviePosterType.FilePoster);

                    Log("Done", MediaScoutMessage.MessageType.Task);
                }
                catch (Exception ex)
                {
                    Log(String.Format("Unable to Change Poster: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                }
            }
        }

        public async Task ShowBackdropDialogAsync(object item, string id, bool isMovie, Season? season, string? file1, string file2, MovieFile? movieFile = null)
        {
            Movie? movie = null;
            TVShow? tvShow = null;
            int seasonNumber = -1;

            string? folderPath;
            if (isMovie)
            {
                movie = item as Movie;
                folderPath = movie!.FolderPath!;
                _context = new TranscriptContext(TranscriptMediaType.Movie, movie.Name, FolderPath: folderPath, FileName: movieFile?.Name);
            }
            else
            {
                tvShow = item as TVShow;
                if (season != null)
                {
                    folderPath = season.FolderPath!;
                    seasonNumber = season.GetNumber();
                }
                else
                {
                    folderPath = tvShow!.FolderPath!;
                }
                _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow!.Name, Season: season != null ? seasonNumber : null, SeasonTitle: season?.Name, FolderPath: folderPath);
            }

            var (decision, selectedPosterXML, selectedPoster) = _dialogService.ShowChangeImageDialog(folderPath, id, isMovie, seasonNumber, false);

            if (decision == ImageWindowDecisionbType.DownloadAll)
            {
                _operationsEngine.ShowCancelButtons();

                AsyncOperation thread = new(String.Format("{0} Backdrop", isMovie ? movie!.Name : tvShow!.Name));
                _operationsEngine.Threads.Add(thread);

                try
                {
                    PosterXML[]? posterArray = isMovie
                       ? await GetMoviePosterArrayAsync(id, true)
                       : await GetTvPosterArrayAsync(id, season, true);

                    _operationsEngine.MaxValue += posterArray?.Length ?? 0;
                    int i = 0;

                    if (posterArray != null)
                    {
                        foreach (PosterXML posterXML in posterArray)
                        {
                            if (thread.IsCancellationRequested) { break; }
                            await thread.WaitIfPausedAsync();

                            try
                            {
                                string filefanart = String.Format("{0}{1}{2}", Path.GetFileNameWithoutExtension(file2), i, Path.GetExtension(file2));
                                Log(String.Format("Saving Backdrop as {0}", Path.GetFileName(filefanart)), MediaScoutMessage.MessageType.Task);
                                await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, filefanart, thread.Cts.Token);

                                // file1 (the shared MyMovies-format backdrop) is null for a per-file
                                // change - see the movieFile != null comment below.
                                if (file1 != null)
                                {
                                    string filebackdrop = String.Format("{0}{1}{2}", Path.GetFileNameWithoutExtension(file1), i, Path.GetExtension(file1));
                                    Log(String.Format("Saving Backdrop as {0}", Path.GetFileName(filebackdrop)), MediaScoutMessage.MessageType.Task);
                                    await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, filebackdrop, thread.Cts.Token);
                                }
                            }
                            catch (Exception ex)
                            {
                                Log(String.Format("Unable to Change Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                            }

                            i++;
                            _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                        }
                    }

                    _operationsEngine.CompleteOperation(thread, "All Backdrops Downloaded", true);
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
                        string fileName = Path.GetFileName(file2);
                        Log(String.Format("Saving Backdrop as {0}", fileName), MediaScoutMessage.MessageType.Task);
                        await _imageDownloadHelper.DownloadToFileAsync(selectedPosterXML!.PosterUri!, file2);
                    }

                    if (Properties.Settings.Default.SaveMyMoviesMeta && file1 != null)
                    {
                        string fileName = Path.GetFileName(file1);
                        Log(String.Format("Saving Backdrop as {0}", fileName), MediaScoutMessage.MessageType.Task);
                        await _imageDownloadHelper.DownloadToFileAsync(selectedPosterXML!.PosterUri!, file1);
                    }

                    SendPosterChanged(isMovie, movie, tvShow, season, MoviePosterType.Backdrop, TVShowPosterType.Backdrop, TVShowPosterType.SeasonBackdrop, movieFile, MoviePosterType.FileBackdrop);

                    Log("Done", MediaScoutMessage.MessageType.Task);
                }
                catch (Exception ex)
                {
                    Log(String.Format("Unable to Change Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                }
            }
            else if (decision == ImageWindowDecisionbType.LocalPosterSelected)
            {
                try
                {
                    string selectedFilePath = selectedPoster!.PosterUri!;

                    if (Properties.Settings.Default.SaveXBMCMeta)
                    {
                        File.Copy(selectedFilePath, file2, true);
                        ImageLoader.NotifyFileChanged(file2);
                    }

                    if (Properties.Settings.Default.SaveMyMoviesMeta && file1 != null)
                    {
                        File.Copy(selectedFilePath, file1, true);
                        ImageLoader.NotifyFileChanged(file1);
                    }

                    SendPosterChanged(isMovie, movie, tvShow, season, MoviePosterType.Backdrop, TVShowPosterType.Backdrop, TVShowPosterType.SeasonBackdrop, movieFile, MoviePosterType.FileBackdrop);

                    Log("Done", MediaScoutMessage.MessageType.Task);
                }
                catch (Exception ex)
                {
                    Log(String.Format("Unable to Change Backdrop: {0}", ex.Message), MediaScoutMessage.MessageType.Error);
                }
            }
        }

        public async Task ShowBannerDialogAsync(TVShow tvShow, Season? season, string id, string filePath)
        {
            bool isSeason = season != null;
            int seasonNumber = isSeason ? season!.GetNumber() : -1;
            _context = new TranscriptContext(TranscriptMediaType.TVShow, tvShow.Name, Season: isSeason ? seasonNumber : null, SeasonTitle: isSeason ? season!.Name : null, FolderPath: isSeason ? season!.FolderPath : tvShow.FolderPath);

            var (downloadAll, selectedPoster) = _dialogService.ShowChangeTVBannerDialog(id, seasonNumber);

            if (downloadAll)
            {
                PosterXML[]? posterArray = await GetTvBannerArrayAsync(id, isSeason ? season : null);
                if (posterArray != null)
                {
                    _operationsEngine.MaxValue += posterArray.Length;
                    int i = 0;
                    foreach (PosterXML posterXML in posterArray)
                    {
                        string file = Path.Combine(isSeason ? season!.FolderPath! : tvShow.FolderPath!, String.Format("banner{0}.jpg", i));
                        Log("Saving Banner (" + posterXML.PosterUri + ") as " + file, MediaScoutMessage.MessageType.Task);
                        try
                        {
                            await _imageDownloadHelper.DownloadToFileAsync(posterXML.PosterUri!, file);
                        }
                        catch (Exception ex)
                        {
                            Log("Unable to Change Banner: " + ex.Message, MediaScoutMessage.MessageType.Error);
                        }
                        i++;
                        _operationsEngine.SetTaskbarProgressValue(++_operationsEngine.CurrentValue);
                    }
                }

                Log("All Banners Downloaded", MediaScoutMessage.MessageType.Task);
            }
            else if (selectedPoster != null)
            {
                Log("Saving Banner (" + selectedPoster.PosterUri + ") as " + filePath, MediaScoutMessage.MessageType.Task);
                try
                {
                    await _imageDownloadHelper.DownloadToFileAsync(selectedPoster.PosterUri!, filePath);
                    if (isSeason)
                    {
                        _messenger.Send(new SeasonImageChangedMessage(season!, TVShowPosterType.SeasonBanner));
                    }
                    else
                    {
                        _messenger.Send(new TVShowImageChangedMessage(tvShow, TVShowPosterType.Banner));
                    }

                    Log("Done", MediaScoutMessage.MessageType.Task);
                }
                catch (Exception ex)
                {
                    Log("Unable to Change Banner: " + ex.Message, MediaScoutMessage.MessageType.Error);
                }
            }
        }

        private void SendPosterChanged(bool isMovie, Movie? movie, TVShow? tvShow, Season? season,
            MoviePosterType moviePosterType, TVShowPosterType tvShowPosterType, TVShowPosterType seasonPosterType,
            MovieFile? movieFile = null, MoviePosterType movieFilePosterType = default)
        {
            if (isMovie)
            {
                if (movieFile != null)
                {
                    _messenger.Send(new MovieFileImageChangedMessage(movieFile, movieFilePosterType));
                }
                else
                {
                    _messenger.Send(new MovieImageChangedMessage(movie!, moviePosterType));
                }
            }
            else if (season == null)
            {
                _messenger.Send(new TVShowImageChangedMessage(tvShow!, tvShowPosterType));
            }
            else
            {
                _messenger.Send(new SeasonImageChangedMessage(season, seasonPosterType));
            }
        }
    }
}
