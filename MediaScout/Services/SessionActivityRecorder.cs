using System;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.Messaging;
using MediaScout.Messages;
using MediaScout.ViewModels;

namespace MediaScout.Services
{
    /// <summary>
    /// Feeds <see cref="SessionActivityStore"/> from the messages the list view models already publish, so no command
    /// needs to know about badges. A "changed" message only fires for an item that was really Processed / Fetched /
    /// Stripped (not skipped or cancelled), and which of the three it was is read from the name of the operation that
    /// is running. Work on a season, episode or file counts towards the show or movie that holds it, because the list
    /// rows are the shows and movies.
    ///
    /// Artwork and subtitle changes are recorded only when no Process / Fetch / Strip is running, since those already
    /// account for the pictures they save.
    /// </summary>
    public sealed class SessionActivityRecorder
    {
        private readonly SessionActivityStore _store;
        private readonly IOperationsEngine _engine;
        private readonly TVShowListViewModel _tvShows;
        private readonly MovieListViewModel _movies;

        public SessionActivityRecorder(SessionActivityStore store, IMessenger messenger, IOperationsEngine engine, TVShowListViewModel tvShows, MovieListViewModel movies)
        {
            (_store, _engine, _tvShows, _movies) = (store, engine, tvShows, movies);

            ApplySettings();

            messenger.Register<SessionActivityRecorder, SessionBadgeSettingsChangedMessage>(this, (r, _) => r.ApplySettings());

            messenger.Register<SessionActivityRecorder, TVShowChangedMessage>(this, (r, m) => r.OnOperationResult(m.IsRemoved, m.TVShow.FolderPath));
            messenger.Register<SessionActivityRecorder, SeasonChangedMessage>(this, (r, m) => r.OnOperationResult(m.IsRemoved, m.Season.TVShow?.FolderPath));
            messenger.Register<SessionActivityRecorder, EpisodeChangedMessage>(this, (r, m) => r.OnOperationResult(m.IsRemoved, m.Episode.Season?.TVShow?.FolderPath));
            messenger.Register<SessionActivityRecorder, MovieChangedMessage>(this, (r, m) => r.OnOperationResult(m.IsRemoved, m.Movie.FolderPath));
            messenger.Register<SessionActivityRecorder, MovieFileChangedMessage>(this, (r, m) => r.OnOperationResult(m.IsRemoved, m.MovieFile.Movie?.FolderPath));

            messenger.Register<SessionActivityRecorder, TVShowImageChangedMessage>(this, (r, m) => r.OnManualChange(m.TVShow.FolderPath, SessionActivity.Artwork));
            messenger.Register<SessionActivityRecorder, SeasonImageChangedMessage>(this, (r, m) => r.OnManualChange(m.Season.TVShow?.FolderPath, SessionActivity.Artwork));
            messenger.Register<SessionActivityRecorder, EpisodePosterImageChangedMessage>(this, (r, m) => r.OnManualChange(m.Episode.Season?.TVShow?.FolderPath, SessionActivity.Artwork));
            messenger.Register<SessionActivityRecorder, MovieImageChangedMessage>(this, (r, m) => r.OnManualChange(m.Movie.FolderPath, SessionActivity.Artwork));
            messenger.Register<SessionActivityRecorder, MovieFileImageChangedMessage>(this, (r, m) => r.OnManualChange(m.MovieFile.Movie?.FolderPath, SessionActivity.Artwork));

            messenger.Register<SessionActivityRecorder, SubtitleFileChangedMessage>(this, (r, m) => r.OnSubtitleChange(m.FilePath));
        }

        /// <summary>Takes Show / Keep from the saved settings, and loads the kept record when it is switched on.</summary>
        private void ApplySettings()
        {
            bool wasEnabled = _store.Enabled;
            _store.Keep = Properties.Settings.Default.KeepSessionBadges;
            _store.Enabled = Properties.Settings.Default.ShowSessionBadges;

            if (_store.Enabled && !wasEnabled)
            {
                _store.LoadAtStart();
            }
        }

        /// <summary>What the running operation is, from its name ("Processing ...", "Fetching ...", "Stripping ..."), or None.</summary>
        public static SessionActivity KindOfOperation(string? operationName) => operationName switch
        {
            null => SessionActivity.None,
            _ when operationName.StartsWith("Processing", StringComparison.Ordinal) => SessionActivity.Processed,
            _ when operationName.StartsWith("Fetching", StringComparison.Ordinal) => SessionActivity.Fetched,
            _ when operationName.StartsWith("Stripping", StringComparison.Ordinal) => SessionActivity.Stripped,
            _ => SessionActivity.None,
        };

        private SessionActivity RunningKind()
        {
            try
            {
                return KindOfOperation(_engine.Threads.LastOrDefault()?.Name);
            }
            catch (InvalidOperationException)
            {
                return SessionActivity.None; // the thread list changed while it was read
            }
        }

        private void OnOperationResult(bool isRemoved, string? folderPath)
        {
            if (!_store.Enabled || isRemoved)
            {
                return;
            }

            _store.Record(folderPath, RunningKind());
        }

        private void OnManualChange(string? folderPath, SessionActivity kind)
        {
            if (_store.Enabled && RunningKind() == SessionActivity.None)
            {
                _store.Record(folderPath, kind);
            }
        }

        // A subtitle change only ever targets the item selected right now (see MainWindow's own handler), so the saved file is
        // matched against the selected show and movie.
        private void OnSubtitleChange(string filePath)
        {
            if (!_store.Enabled || RunningKind() != SessionActivity.None)
            {
                return;
            }

            foreach (string? folder in new[] { _tvShows.SelectedTVShow?.FolderPath, _movies.SelectedMovie?.FolderPath })
            {
                if (!string.IsNullOrEmpty(folder) && filePath.StartsWith(SessionActivityStore.Normalise(folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    _store.Record(folder, SessionActivity.Subtitles);
                }
            }
        }
    }
}
