using System.Collections.ObjectModel;
using System.Net.Http;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Helpers;
using MediaScout.MetadataService.OpenSubtitles;
using MediaScout.MetadataService.TMDB.v3;
using MediaScout.MetadataService.TVDB.v4;
using MediaScout.Scouts;
using MediaScout.Services;
using MediaScout.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaScout.Tests.Support;

/// <summary>
/// Builds the real <see cref="MainWindow"/> with fake services, so its row templates, context menus, menu bar and busy
/// gating can be inspected (and captured to PNG) without launching the app. Its settings are the test host's own
/// defaults - the test process has a different settings identity from the installed or dev app, so the user's real
/// settings are neither read nor written - and nothing is loaded from disk until a test adds items itself.
/// </summary>
internal static class MainWindowHost
{
    public static MainWindow Create(out MovieListViewModel movies, out TVShowListViewModel tvShows, IDialogService? dialogService = null)
    {
        WeakReferenceMessenger messenger = new();
        // Accepts every operation, so a ViewModel command (Strip, say) really runs instead of returning at once.
        IOperationsEngine engine = FakeService.Create<IOperationsEngine>(("TryBeginOperation", true), ("get_Threads", new Collection<AsyncOperation>()));
        IMetadataSearchService search = FakeService.Create<IMetadataSearchService>();
        IDialogService dialogs = dialogService ?? FakeService.Create<IDialogService>();
        IImagePickerService images = FakeService.Create<IImagePickerService>();
        ITMDBMetadataService tmdb = FakeService.Create<ITMDBMetadataService>();
        ITVDBMetadataService tvdb = FakeService.Create<ITVDBMetadataService>();
        IOpenSubtitlesMetadataService subtitles = FakeService.Create<IOpenSubtitlesMetadataService>();
        ImageDownloadHelper download = new(new HttpClient(), messenger);
        SubtitleDownloadHelper subtitleDownload = new(subtitles, messenger);

        movies = new MovieListViewModel(engine, messenger, search, dialogs, FakeService.Create<IMovieScoutFactory>(), images, tmdb, download, subtitles, subtitleDownload);
        tvShows = new TVShowListViewModel(engine, messenger, search, dialogs, download, FakeService.Create<ITVScoutFactory>(), images, tvdb, subtitles, subtitleDownload);
        TranscriptViewModel transcript = new(dialogs);
        StatusBarViewModel status = new(movies, tvShows, transcript, messenger);

        return new MainWindow(1, null!, null!, NullLogger<MainWindow>.Instance, transcript, movies, tvShows, status, engine, new OperationBarViewModel(), messenger, search, images);
    }
}
