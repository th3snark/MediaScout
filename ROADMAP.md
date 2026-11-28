# Roadmap

The single place for work that has been deferred, planned or left for later. Nothing here is promised or scheduled; it is a backlog, roughly grouped by theme. For what has already shipped, see [`RELEASE_NOTES.md`](RELEASE_NOTES.md).

Keep this file current: when a piece of work is deferred, add it here instead of leaving a `TODO` comment or a note in a commit message; when something ships, delete it here (the release note is the record). Items under **Decided against** stay so the same ground isn't re-covered without new evidence.

_Last reviewed: 28-Nov-2026 against the code._

## Open items

None at the moment. New work comes from the issue tracker or a later full code review.

## Feedback

Bug reports and ideas go to the [issue tracker](https://github.com/th3snark/MediaScout/issues); see [`CONTRIBUTING.md`](CONTRIBUTING.md). New issues belong under Open items once triaged.

## Decided against

- **A Process-time reminder that the settings differ from the current preset**: the "(modified)" marker on the Presets tab and the `*` in the window title already show it, and a run with changed settings puts no one at risk. Build it only if users ask (it must not interrupt a run: a Transcript line, or off by default). Decided against on 28-Nov-2026.
- **Absolute episode numbering** (anime-style `Show - 123.mkv`): date-based names and a season folder's season for an `E05`-only name already work. Absolute numbers would need TVDB's absolute order and a per-show choice, since `Show - 102` also reads as season 1, episode 2 and a wrong match renames files. No one has asked for it; build it only if users request it. Decided against on 28-Nov-2026.
- **Shrinking `MainWindow.xaml.cs` and the two list ViewModels**: `MainWindow.xaml.cs` is about 2,900 lines (menu and button click forwarders, settings live-apply) and `TVShowListViewModel` / `MovieListViewModel` about 2,000 and 1,500, after the transcript routing, drop-box rules and folder-monitor watchers were already moved out. Not worth a refactor of its own; it may be revisited as part of a later full code review. Decided against on 28-Nov-2026.
- **Enforcing the naming rule (`IDE1006`)**: the naming rules stay at `suggestion`. A count on 27-Oct-2026 found about 480 violations (mostly WinForms-style handlers such as `btnCancel_Click` and bare `_` names) that the editorconfig cannot exempt by pattern; a sweep is too little benefit for now. Decided against on 28-Nov-2026.
- **Named placeholders in naming formats**: the Movie and TV file and folder formats keep their numbered placeholders (`{0}`, `{1}`, ...). Switching to named ones would mean migrating saved settings, presets and every per-title `mediascout.overrides.json` beside the media, where a mistake renames files. Decided against on 28-Nov-2026.
- **Season-level cast/crew, and show-level crew or guest stars**: the data isn't there. TVDB's season data has no characters, show-level characters are always plain actors, and Kodi's NFO has no matching fields. Re-verify TVDB and the NFO spec before reopening.
- **Episode-level Cast / Guest Stars / Crew tabs**: built and then removed; TVDB's per-episode data was too sparse to be useful. (TV Show Crew from TMDB did ship.)
- **Per-title detection keywords, a fixed title replacement field, and hiding the overrides file**: not needed. Storyville-style seasons work with the default Season keyword now that a repeated year is dropped from names; a title can already be replaced by typing literal text into a title's own formats; a visible `mediascout.overrides.json` is easier to find and delete, and Windows will not overwrite a hidden file.
- **Subtitle upload and edit (OpenSubtitles)**: the service library deliberately doesn't wrap `POST /subtitles` or `PATCH /subtitles/{id}`.
- **XML doc comments and broader analyzers**: turning on `GenerateDocumentationFile` produces about 3,900 `CS1591` warnings for no benefit in an app. `AnalysisLevel=latest-recommended` was tried on 14-Nov-2026 and gave about 1,000 distinct warnings (culture rules `CA1305`/`CA1304`/`CA1310`, test-style naming `CA1707`, public fields `CA1051`, and similar) that don't fit this app; only nullable warnings are build errors (`Directory.Build.props`).
- **`string.Format` to interpolation**: there are 274 call sites in 31 files, many with format specifiers or escaped braces. A bulk conversion risks changing output for a cosmetic gain. `NamingFormatter` must stay on `string.Format` regardless, because the format string is user-supplied. Convert a file only when it is being edited anyway.
- **File-scoped namespaces**: about 185 files would change for a purely cosmetic gain, every file would show as changed in `git blame`, and `dotnet format`'s namespace fixer crashes on the solution (a scripted conversion would be needed).
- **`System.Threading.Lock` for the service contexts' lock fields**: `ImageConfigurationLock` and `LatestApiSpecVersionLock` are public `object` fields on the TMDB and TVDB context classes, so changing their type is a breaking API change for no practical gain. The app's own private locks already use `Lock`.
- **`ArgumentNullException.ThrowIfNull` for `x ?? throw new ArgumentNullException(nameof(x))`**: the constructors already use that idiom with `nameof`, so there is nothing to gain. Only the two string-literal throws in `DispatchingCollection` were converted.
- **Async dispatcher calls in `DispatchingCollection`**: its `Add`, `Clear` and `Remove` marshal synchronously (`Dispatcher.Invoke` at `Send` priority) and callers rely on the change being visible immediately, in order, and on `Remove`'s return value. Switching to `InvokeAsync` would break that for no user-visible benefit.
- **Failing loudly when `ImageLoader` was never initialised**: the fallback `HttpClient` is deliberate, because the XAML designer and unit tests construct controls outside the DI container. It is now a `Lazy` so it can't be created twice.
- **Moving the preset and overrides file reads off the calling thread**: they run in background directory scans or the scouts, and each is one existence check plus a tiny file. There is nothing to fix.
- **Further UI test coverage**: `UpdateDialog` (needs an installed Velopack copy; installs are tested by hand), whether a delete lands in the Recycle Bin (it would mean reading the real bin; the tests check the files are gone), and busy-greying beyond the TV naming-overrides commands (the shared busy rule is covered by `OperationsEngineTests` and `OperationRunnerTests`). The Process All Movies dialog is covered. Decided against on 15-Nov-2026.
- **Parsing the cached TMDB endpoints straight from the response stream**: the uncached TMDB calls now parse from the stream, but the cached ones (movie, TV show, credits and similar) keep reading the body to a string because the cache stores that raw JSON. Not worth changing for a saving that only shows with very large payloads. Decided against on 15-Nov-2026.
- **TVDB v3**: support was removed; only v4 is supported.
- **Full edition support**: an edition token, a per-file edition stored by MediaScout, a "Set edition" action and a Plex-or-Jellyfin syntax setting. The shipped behaviour keeps a label the user already wrote (Jellyfin and Emby `" - label"`, Plex `{edition-label}`); building more is only worth it if someone asks, because the two conventions conflict and a library shared by both players can follow only one. Decided against on 18-Nov-2026.
- **More media players**: Infuse reads a movie `.nfo` and artwork only when they are named like the video (`Inception-2010.nfo`, not `movie.nfo`) and says local TV metadata is not supported; MediaPortal has its own `.nfo` flavours and a small audience; Serviio's `.nfo` support rests on a 2011 forum post (worth a quick test with a sample library before claiming it); Universal Media Server is reported to ignore `.nfo` files; Synology Video Station uses its own `.vsmeta` files. Kodi-based systems (LibreELEC, OSMC, CoreELEC) are named, since they read what Kodi does. Decided against on 18-Nov-2026.
- **TV genre or grouping folders, per-episode subfolders, `.plexmatch`, flat movie libraries kept flat, and alternate episode orders**: no player documents grouping folders for TV (adding each group as its own TV folder already works); per-episode subfolders are discouraged by Emby; the rest cost a lot for few users. A flat movie library is converted to a folder per movie by design. Decided against on 18-Nov-2026.
- **Dialogs to MVVM, the last two**: `AppMessageBoxWindow` (dynamic buttons and Win32 interop; its pure rules are already static and tested) and `CreditsDialog` (static text, nothing to move). Every other dialog keeps its logic in a view model, including the Settings dialog and its ten panels (`ViewModels/Settings/`) and the three image-choice dialogs (`ViewModels/Dialogs/`). Left as they are on 15-Nov-2026.
- **Further ORIGINS research**: who founded TV Scout and what happened between the CodePlex era and the 2020 GitHub import. The research done is enough; the open questions stay recorded in `ORIGINS.md`. Decided against on 15-Nov-2026.
- **CI on pushes and pull requests**: the checks take too long to run on every push, so the only workflow stays the tag-triggered release one, which gates on build, format and offline tests. Decided against on 15-Nov-2026.
- **Anonymous usage ping**: an opt-out startup/install/update ping to a Worker-backed stats page. Decided against on 15-Nov-2026; the app will not phone home.
- **TMDB v4 (custom Lists, user auth) in the app**: the service library stays, but the app will not register or use it. Decided against on 15-Nov-2026.

## See also

- [`ORIGINS.md`](ORIGINS.md): project history and its open research questions.
- [`RELEASE_NOTES.md`](RELEASE_NOTES.md): what has shipped.
