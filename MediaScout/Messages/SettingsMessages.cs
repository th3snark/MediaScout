namespace MediaScout.Messages
{
    // Published by SettingsDialog as the user edits a setting that MainWindow has already cached
    // into a field (or, for the two DropBox path messages, into an already-constructed
    // FileSystemWatcher) - lets SettingsDialog stay decoupled from MainWindow beyond the handful
    // of direct calls it still needs (cache management, full re-init on Reset). See the Settings
    // live-apply phase plan history for the reasoning.
    public sealed record AllowedFileTypesChangedMessage(string AllowedFileTypes);

    public sealed record TVFoldersChangedMessage;

    public sealed record MovieFoldersChangedMessage;

    public sealed record TVFSWatcherEnabledChangedMessage(bool Enabled);

    public sealed record MovieFSWatcherEnabledChangedMessage(bool Enabled);

    public sealed record TVDropBoxPathChangedMessage(string NewPath);

    public sealed record MovieDropBoxPathChangedMessage(string NewPath);

    // Published whenever SaveMyMoviesMeta or SaveXBMCMeta changes - lets MovieListViewModel/
    // TVShowListViewModel keep their CanEditMetadata flag (which gates the Detail panels' editable
    // fields and Save buttons) live without an app restart.
    public sealed record SaveFormatSettingsChangedMessage;

    // Published when the active preset (or whether the live settings still match it) may have changed: after a preset is opened,
    // saved or deleted, and as included settings are edited. The main window title and the Presets panel header follow it.
    public sealed record ActivePresetChangedMessage;

    // Published when the Show session badges / Keep session badges setting changes, so the badge record follows it at once.
    public sealed record SessionBadgeSettingsChangedMessage;
}
