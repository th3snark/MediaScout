# Release Notes

What changed in each version of MediaScout, newest first.

## 3.2.7.0 — 28-Nov-2026

* The Delete and Delete All buttons in Manage Subtitles now say that the files go to the Recycle Bin, as they always have. Before, their tooltips said the files were removed permanently.

## 3.2.6.0 — 28-Nov-2026

* Saving changes to a preset still names it and lists what differs before replacing it, and the question now has a "Don't ask again" tick box. To be asked again, tick Ask Before Save Replaces a Preset on the Presets tab in Settings.
* File > Open now starts on the preset you are using. Before, it always started on the first one in the list.
* Clear Overrides in the Naming Overrides dialog now asks first and sends the overrides file to the Recycle Bin, as the Clear Naming Overrides menu items do. Saving the dialog with every box blank also sends the file to the Recycle Bin instead of deleting it.
* The Naming Overrides dialog's example file name now shows "Episode Name" until a show's episodes have been looked up. Before, it showed the episode's file name with its extension twice.

## 3.2.5.0 — 19-Nov-2026

* The badges in the movie and TV show lists now always show at the right of each row. Before, they could sit out of sight until the list was widened, or when long names were scrolled into view. A name too long for the list now ends in "…".
* When Process asks you for a search term, the dialog now also fills in the year and the TMDB or TheTVDB ID when they are already known, for a more exact search. Clear either one before pressing Search to leave it out.
* A TV show's Specials folder is now renamed when you change the Special Format. Before, a folder named under the old format (such as `Green Wing - Specials`) was skipped and kept its old name.
* Changing Show Session Badges, Remember Badges Between Sessions, Start Tab, Start Maximised, Font Size or the Transcript's dock mode now counts as a change to your preset, so Save stores them. Before, Save said there was nothing to save. Opening a preset now also applies its font size and Transcript position straight away.

## 3.2.4.0 — 18-Nov-2026

* The session badges in the movie and TV show lists are now easier to see: each is a white icon on a coloured disc, with its own colour for Processed, Metadata fetched, Stripped, Artwork changed and Subtitles changed, instead of a faint icon that was hard to make out on the white list.

## 3.2.3.0 — 18-Nov-2026

* Video files whose extension is in capital letters (such as `HEAT.MKV`) now appear in the movie, season and episode lists, as they already did when processed, and the Video Filetypes setting no longer minds capitals or a space after a semicolon.
* Remove Poster, Remove Backdrop and Remove Banner (and removing an episode picture) now send the picture to the Recycle Bin instead of deleting it for good, as Strip already does, so a mistaken click can be undone from the Recycle Bin.
* Movies and episodes split over several files and named with part, pt, disc, disk or dvd as well as cd (such as `Heat - part1.mkv` and `Heat - part2.mkv`) now keep their part marker when renamed, so Kodi, Plex, Jellyfin and Emby can still play them as one; before, only cd parts did and the others were renamed to `Heat` and `Heat #2`. A title that merely ends in "Part 2" is left alone.
* A video named as an extra beside a movie or episode (such as `Heat (1995)-featurette.mkv`, or one ending -behindthescenes, -deleted, -scene, -clip, -interview, -short, -other or -extra) is no longer renamed as if it were the film or the episode, so it can no longer take its place or turn it into `Heat #2`. A title that merely contains the word trailer or sample (such as Trailer Park Boys) is no longer taken for a trailer or sample.
* Two versions of one film kept in the same folder and told apart the way Jellyfin and Emby expect (`Blade Runner (1982) - Final Cut.mkv`) or Plex does (`{edition-Director's Cut}` on the file or on its folder) now keep that label when Process renames them, instead of becoming `Blade Runner` and `Blade Runner #2` (and, for Plex editions in folders of their own, being merged into one folder). Two versions of an episode that differ by a ` - label`, such as `... - 1080p` and `... - 4K`, are kept apart the same way. A scene-style release name is still cleaned up as before, and an edition tag is no longer part of the search for a title.
* Deleting a local picture in the Change Poster, Backdrop, Banner and Person Image dialogs now sends it to the Recycle Bin, and the question says so, instead of deleting it for good ("This cannot be undone"). A network drive has no Recycle Bin, so a picture there is still removed straight away.
* The `.nfo` files now also carry each title's IDs as `<uniqueid>` tags (TMDB for movies, TheTVDB for shows and episodes, plus IMDb where known), the rating with its source and vote count as `<ratings>`, and each movie's full release date as `<premiered>`. These are the tags Plex's NFO agent and current versions of Kodi read; the older `<id>`, `<rating>` and `<year>` are still written. A title picks this up the next time it is Processed or Fetched, or saved from its detail panel.
* A video file that holds more than one episode (named like `S01E01E02`, `S01E01-E03`, `s01e01-03` or `1x01-1x02`) is now processed as all of them: it is renamed with the range in the style of your naming format (such as `Show - 01x01-01x02 - Pilot + Second.mkv`), and its `.nfo` describes every episode, so Kodi, Plex, Jellyfin and Emby list each one. Before, only the first episode was read and the rename dropped the rest.
* A movie or show whose folder (or a loose file) carries an ID tag of the kind Kodi, Plex, Jellyfin and Emby read, such as `The Matrix (1999) {tmdb-603}` or `Breaking Bad (2008) [tvdbid-81189]`, is now matched to that ID straight away, without a search or a question, once TMDB or TheTVDB confirms it; the transcript says which ID was used. A movie's IMDb tag is looked up through TMDB, and a show's IMDb or TMDB tag through TheTVDB. The tag is also left out of the search term when a search is still needed.
* The naming formats can now put the ID tag into a name, so a rename keeps it for Kodi, Plex, Jellyfin and Emby: `{7}` and `{8}` give a movie's `{tmdb-603}` or `[tmdbid-603]`, and `{2}` and `{3}` give a show folder's `{tvdb-81189}` or `[tvdbid-81189]`. Existing formats are unchanged. A folder's year is no longer read from the digits of an ID tag.
* The movie and TV show lists now leave out a NAS's and Windows' own housekeeping folders (such as `@eaDir`, `#recycle` and hidden folders), which showed up as movies or shows. Movies kept as DVD or Blu-ray folders (`VIDEO_TS`, `BDMV`) or as ISO images inside a genre folder are now found, the extras folders Jellyfin and Emby use (Deleted Scenes, Interviews, Shorts and others) are no longer taken for movies, and movies can be grouped up to three folders deep.
* New **Add Common Types** button under Settings > General > Video Filetypes adds the video types players commonly play that your list lacks (`.m4v`, `.mov`, `.ts`, `.m2ts`, `.webm` and others), keeping the ones you already have. A new install allows these from the start.
* A daily show's episodes named by their air date (such as `Colbert 2011-11-15.mkv`, or `15-11-2011`) are now matched to the episode that aired that day, and an episode named with only an episode number (such as `Show - E05.mkv` or `ep05`) inside a season folder takes that folder's season. Before, both were skipped as unreadable.
* With Move Unsorted Files switched off in Settings > TV Shows, episodes kept directly in a show's folder, without season folders (a layout Kodi and Emby allow), are now processed where they are: renamed and given their metadata, instead of being skipped.
* The `.nfo` files now list each genre, studio, director and writer in a tag of its own (`<genre>Action</genre><genre>Drama</genre>`), the way Kodi, Plex, Jellyfin and Emby read them; before, they were written together as one `|Action||Drama|` value that a player could show as a single odd genre. Files written before are still read, and are rewritten in the new form the next time a title is Processed, Fetched or saved.

## 3.2.2.0 — 18-Nov-2026

* New optional session badges: tick Settings > General > Show Session Badges and each movie and TV show in the lists gets small icons for what you have done to it (Processed, Metadata fetched, Stripped, Artwork changed, Subtitles changed), with the times in a tooltip. Work on a season, episode or file counts towards its show or movie. They are cleared when MediaScout closes unless you also tick Remember Badges Between Sessions, and View > Clear Session Badges removes them at any time.
* Open on TMDB and Open on TVDB now find a title that has no match yet when its folder name includes a year (such as `300 (2007)`): the search uses just the title instead of adding the year, which the sites' search could not match.

## 3.2.1.0 — 17-Nov-2026

* MediaScout now keeps track of which preset your settings came from. Settings > Presets opens with a "Current preset" heading showing its name and description, the main window's title names it (`MediaScout [My Preset]`), and both add "modified" (a `*` in the title) as soon as you change a setting a preset carries. The preset is remembered between sessions, and a fresh install, or Reset, starts on the built-in preset that matches.
* New File > Open, Save and Save As menu items (Ctrl+O, Ctrl+S, Ctrl+Shift+S), and a Save button on the Presets tab, work from that current preset; "Load" is now called "Open". Save names the preset it is about to replace, with its description and the settings that differ, and tells you when there is nothing to save. On a built-in preset, or settings that are not saved as a preset yet, Save opens Save As already filled in (for example "Default (copy)" or "My Settings") with a line explaining why, instead of blank boxes.
* Opening a preset no longer always warns "this cannot be undone": it asks only when you have changed settings since the current preset was saved, and then offers to save them first, discard them, or cancel.
* Movies kept in genre folders (such as `Movies\Action\Heat (1995)`) are now found and listed together with the rest of your collection, instead of the genre folder showing up as a single movie. They are processed, renamed and merged in place, inside their genre folder, and loose video files in a genre folder get their own "Unsorted Files" entry.
* A show or movie whose title is only a number (such as "1923") no longer leaves the search box empty when MediaScout offers a search term.
* The first-run wizard's API Keys page no longer cuts off the Subtitles Password row or runs its text under the heading: the window is a little larger, the page scrolls if it still does not fit, and the Show boxes line up.
* In the Select Subtitle dialog a long release name now ends in an ellipsis (hover for the whole name) instead of being cut off mid-word, and the dialog is wide enough to give that column room.

## 3.2.0.0 — 17-Nov-2026

* Subtitles from OpenSubtitles now work the way OpenSubtitles asks: MediaScout has its own application key, so you no longer create or enter an API key. Instead, enter your own OpenSubtitles username and password under Settings > Service Authentication (or in the first-run wizard), and downloads count against your own daily allowance; without signing in only a few downloads a day work. Your password is stored encrypted for your Windows account. Any OpenSubtitles API key you entered before is no longer used.
* Signing in to OpenSubtitles now applies to every download in a session (before, the sign-in was not sent on later requests), and the credit "Subtitles provided by OpenSubtitles.com" now appears in the Subtitles settings, the Select Subtitle dialog and the Credits page.
* Fixed the TVDB API Key and Pin boxes in Settings > Service Authentication showing empty (and ignoring anything typed into them) even when a key was saved; they now show the saved values like the TMDB box does, and "Show Keys" reveals them.
* Typing a genre such as "Thriller" (or part of one) into the search box above the TV Shows and Movies lists now finds the titles with that genre straight away; before, genres never matched, and even once they did they were only known for titles you had already selected.
* A video file whose name differs from the naming format only by capital letters (for example `show - 01x01 - pilot.mkv`) is now renamed to the format's capitals during Process, instead of being left alone with a "Could not find a free name" warning.
* New Help > Support MediaScout link (also in About, and as one quiet line in the update dialog) that opens the page where you can leave an optional tip. MediaScout is as free and complete as before whether or not you do, and nothing changes for those who do.
* Help > Report a Bug / Suggest a Feature now opens the issue tracker on the MediaScout repository, which replaces the separate feedback site.
* MediaScout is more careful with what it downloads and opens: it only follows web links that start with http or https, caps the size of an image it downloads, checks the downloaded ffmpeg tool against its published checksum, and follows OpenSubtitles download links only on opensubtitles.com.
* A folder or file name built from a title can no longer end in a dot or space, be "." or "..", or be a reserved Windows device name (such as CON or NUL), so a title like that is now renamed safely instead of failing.

## 3.1.2.0 — 15-Nov-2026

* Cancel and Cancel All now also stop a manual Change Subtitle search or download, and fetching a single actor's image, instead of waiting for them to finish.
* Settings, the first-run wizard, tooltips and the built-in presets now say just "Kodi" and "Emby/Jellyfin" instead of "Kodi/XBMC" and "Emby/Jellyfin/MediaBrowser". The two built-in metadata presets are renamed to match and are recreated under their new names the first time this version starts; your own presets are untouched.

## 3.1.1.0 — 15-Nov-2026

* Fixed the first-run wizard: finishing it with an API key entered no longer ends in an error as MediaScout restarts, and the restarted MediaScout no longer shows the wizard a second time.
* Fixed a movie, show or episode that you re-matched keeping its old title, description and year when an older metadata file from the other format (such as `mymovies.xml`) was still in its folder; the most recently saved file is now the one shown.
* The Change Poster, Backdrop, Person Image and Banner dialogs now share one layout: "Available online" and "On disk" headings, the same buttons at the bottom right as every other dialog, and a short empty message instead of a huge one. The banner list shows each banner's size and file name.
* The subtitle dialogs have a plain heading and the standard buttons, show the episode (such as S01E02) as well as the show, no longer cut off their column headings, and say so when there is nothing to list.
* Small layout fixes: Save Preset, Update and the naming-format dialog fit their contents, Select Movie Title explains the choice, and the Set Folders list says when it is empty.
* Lists inside dialogs (Process All Movies, the subtitle lists) now have the same faint row and column lines as the Details views.

## 3.1.0.0 — 15-Nov-2026

* In the Transcript, Ctrl+End jumps to the newest message and keeps following new ones as they arrive, and Ctrl+Home jumps to the first message. Both are also in the Transcript's right-click menu, so you can scroll up to read an error while a long run continues and return to the live end in one keystroke.
* Cancel, Cancel All and skipping the current item now stop a TMDB or TVDB lookup that is still waiting for a reply, instead of waiting for it to finish.
* Skipping a show at the "match once" step of a multi-season or multi-file Process now finishes the run cleanly, instead of leaving the cancel buttons showing.
* The Seasons list (Large, Small and Details views) is now ordered by season number, so Season 2 comes before Season 10 even when the folders are not zero-padded, with Specials always last.
* In the Details view of the Seasons, Episodes and Movie Files lists, selecting several rows and choosing Process, Strip (or Fetch for episodes) now acts on all the selected rows instead of just one.
* A season folder named without the word "Season" (for example `2023`, under a Season Format of `{1}`, global or per title) now appears in the Seasons list after a reload.
* A season's poster, backdrop and banner now appear as soon as Process or Fetch downloads them, without reselecting the season.
* When a title has both `backdrop.jpg` and `fanart.jpg`, the backdrop shown now follows the metadata format you have enabled (`fanart.jpg` when only Kodi/XBMC is on) instead of always `backdrop.jpg`.
* Saving an edited show or movie that had only one of the two metadata formats on disk no longer writes the other format without its cast.
* Searching for a TV show now looks through up to 200 TVDB results instead of 50, so a show TVDB files under another name appears: searching "The Bridge" now finds Bron (2011), which used to need "Bron".
* The Year box in the TV show search dialog now does something: the search is limited to shows first aired that year, and if nothing in that is called what you searched for it searches again without the year, so a wrong year can no longer hide the show.
* The movie search does the same when the year you enter is wrong: it falls back to a search without the year instead of listing only look-alike titles (a search for "Heat" with the year 1994 used to hide Heat from 1995).
* Closing the Settings dialog while a text box still has focus now keeps what was typed in it.
* New "Auto Select TV Show Title" setting under Settings > Metadata, on by default. Turn it off to be asked, when you Process a show, which of the other names TVDB lists for it (aliases and translated titles) to use.
* The Process All Movies dialog and the movie and TV search results are tidier: results show each movie's poster with even spacing around it, and a show TVDB lists with the year already in its title (such as Bron (2011)) no longer shows the year twice.
* The Settings dialog lines up each tab's boxes and drop-downs just after its longest label instead of leaving a wide gap.
* Text boxes in dialogs and the main window no longer pad wrapped text with extra spaces to make it line up on the right.
* The About dialog opens centred on the MediaScout window, and its licence text can now grow with the text size. The Credits dialog shows all three credits without scrolling.
* The Metadata Services dialog no longer clips its text, lines up its values, and shows each service in its own card with the status of its API check.
* Buttons that are switched off now stay dark with muted text instead of turning into a light grey box, and hovering or pressing a button now uses a darker blue so the white text stays readable.
* The first-run setup wizard now matches the rest of MediaScout, with readable page titles, a Back button on every page after the first, and Next or Finish in the same place on each page. The API Keys page now explains what each key is for, that you can skip it, and that MediaScout restarts on Finish if you enter one.

## 3.0.59.0 — 14-Nov-2026

* The Pause, Cancel and Cancel All buttons now sit together in an amber panel with a border, so they are easy to spot while an operation runs.
* Message boxes (confirmations, errors and notices) are now drawn in MediaScout's own style instead of the plain Windows look, with the same buttons, icons and keyboard shortcuts.
* The Strip and Clear Cache confirmations now have No selected, so pressing Enter no longer starts a deletion.
* Fixed Process skipping its own output with "Unable to extract" when a custom file name format writes the season as bare digits before the E (`01E01`).
* Metadata files, presets and settings are now saved so that a crash or power cut part-way through a save leaves the previous file instead of a damaged one.

## 3.0.58.0 — 14-Nov-2026

* New **Start Maximised** option (Settings > General > Startup), and a `/Maximized` command-line switch for a single launch, open the MediaScout window maximised.
* The Settings dialog is wider, always fits on screen so its Close button stays reachable, and shows the Movies and TV Shows Processing Options in three columns.
* TV season folders now have their own **Season Folder Zero Pad** setting, separate from **Season Num Zero Pad** (now file names only), so a folder named `Season 1` can hold `S01E01` episodes; your existing naming is unchanged.
* Folder and file names no longer repeat a year (`The Bridge (2011) (2011)`, `Season 2023 (2023)`), and the example names in Settings now match what a rename really produces.
* New **Naming Overrides...** option (right-click a matched show or movie) gives that one title its own folder, season, Specials or file name format, with a live preview, a badge in the lists, and a red warning when a format would hide seasons from the Seasons list; overrides apply only while the folder stays matched to the same title.
* Naming overrides can be cleared for one title (or a selection) with **Clear Naming Overrides**, or for the whole list from **Tools > Clear All TV Show / Movie Naming Overrides...**; each asks first and sends the files to the Recycle Bin.
* Process no longer loses a video when two files of the same name meet, whether in a folder merge or a loose "Unsorted" file moved into a folder: both are kept, the newcomer taking a numbered name (`... #2`), with no overwrite prompt whatever Overwrite Files is set to.
* Fixed Process freezing or hanging when a show was merged into an existing folder (`The Bridge` into `The Bridge (2011)`) or when two files in a folder were for the same episode.
* Fixed Specials and season folders: a Specials folder is no longer treated as having no season number or mistaken for season 2005 by a year in its name, and merging a show into an existing folder no longer errors or leaves an empty folder behind.
* A folder whose new name differs only by capital letters is now corrected quietly instead of stopping Process to ask.
* A damaged metadata file (`tvshow.nfo`, `series.xml`, `movie.nfo`...) no longer stops Process, Fetch or Reload with a pop-up; it is reported as a Transcript warning, left alone, and the title is treated as having no metadata yet.
* Fixed MediaScout closing with an error when choosing **Change Image...** on a cast or crew member, reloading a single show or movie whose folder was renamed or deleted outside MediaScout, or clearing a monitored folder in Settings.
* Fixed folder monitoring running the same new file more than once, and stopping for good after one file failed to process.
* Right-clicking an unselected row in the Details view of the Seasons, Episodes and Movie Files lists now selects just that row, so Process or Strip acts on the row you clicked.
* Rows in the show, season, episode, movie and movie-file lists are now announced by name to screen readers.
* Window and message-box titles now start with `MediaScout - ` and name their purpose (`MediaScout - Settings`, `MediaScout - Strip`), and the Strip confirmations name the item in their text.

## 3.0.57.0 — 12-Nov-2026

* Much faster metadata lookups: a full Process All of a large TV library now takes minutes rather than the better part of an hour.
* TV show seasons now show their own title and description when TVDB has them (for example "Season 2: Spook Street"), in the Seasons list, on the season tiles and in the Episodes heading, and the Season Format setting can include the title with `{4}`.
* With Kodi/XBMC metadata enabled, season titles and descriptions are also saved for your media player (in `tvshow.nfo`, and a new `season.nfo` for Emby and Jellyfin) when a show is fetched with Force Update or re-matched; Strip removes `season.nfo`.
* Fixed an error when a season folder name contained a bracketed year, such as `The Bridge (2011) - Season 04 (2011)`.
* Process All now searches for the same show name as processing a show on its own, instead of the folder name with the year added.
* Missing artwork or cast, and episode files TVDB doesn't list, are now reported as warnings rather than errors, and aborting or skipping an operation no longer logs "A task was canceled" errors.

## 3.0.56.0 — 11-Nov-2026

* Updated the library used to read video details and capture thumbnails; results are unchanged.

## 3.0.55.0 — 11-Nov-2026

* Fixed the Transcript panel opening at the top-left corner of the screen, over the app's title bar and menu, when set to Floating; it now opens along the bottom of the main window and remembers where you move it.
* Fixed the View > Transcript menu not showing a checkmark next to Floating while the panel was floating, and showing a stale Dock Location choice instead.
* Fixed Fetch All (movies and TV shows) stopping after the first item with a "Collection was modified" error; Strip All and Process All for TV shows had the same problem.
* Updated the app to .NET 11 and refreshed its bundled libraries, including the docking framework.

## 3.0.54.0 — 23-Sep-2026

* Presets now include your subtitle download settings (languages, forced/SDH, auto-select, machine-translation exclusion), so Save As/Load correctly capture and restore them like every other option; built-in presets also now refresh automatically after an update instead of needing a manual "Restore Built-in Presets" click.
* Fixed a TV show's Specials folder sometimes disappearing from the Seasons list after being renamed under a custom Special Format, and fixed a crash that could interrupt a TV show reprocess right after it had already finished successfully.

## 3.0.53.0 — 23-Sep-2026

* New TV Shows **Season Format** and **Special Format** settings name season and Specials folders from the series name, season number and start/end year, with a live preview; the existing Season/Specials fields now only recognise an already-renamed folder.
* Fixed several Settings dialog keyboard shortcuts assigned to two fields at once, and added the missing one for "Download All Season Banners".

## 3.0.52.0 — 22-Sep-2026

* New TV Shows **Folder Format** setting names a show's folder from variables such as First Aired Year, and the episode File Format gains a First Aired Year variable.
* Movies' "Dir Format" setting is now "Folder Format", and any custom pattern carries over.
* Fixed folder names showing a stray empty `()`/`[]` or a dangling `-` when an optional variable such as the year is unavailable.
* The Season and Specials folder-name fields moved into TV Shows File & Folder Naming, and a changed Specials name is now actually saved.
* Removed the duplicate Poster/Backdrop/Banner options from the Movie File, Episode and Season right-click menus; manage images by right-clicking the image itself.
* Fixed a spurious "not a season folder" warning for MediaScout's own cast/crew image folder during TV scans.

## 3.0.51.0 — 22-Sep-2026

* Fixed automatic subtitle downloads never correctly flagging a frame-accurate match for your file due to an OpenSubtitles field mismatch.
* Added a hidden-by-default "Subtitle Hash" column to the Movie Files/Episodes Details grids, and fixed the Change Subtitle dialog's match-row highlight not showing.
* Fixed "Change Subtitle..." on TV episodes always failing with "no season/episode number to search by", even for an episode that was already correctly matched and processed.

## 3.0.50.0 — 21-Sep-2026

* The Movie File, Season and Episode breadcrumbs now show the folder/file name and season/episode numbers rather than the fetched title and year, so they make sense before metadata is fetched; episode titles gain an "Episode n:" prefix and the Seasons panel names the selected season below the breadcrumb.
* Fixed the Episode panel's title wrapping too early instead of using the full width.
* Process All/Selected no longer asks for the show or movie title on every item in a batch; it asks once.

## 3.0.49.0 — 20-Sep-2026 to 21-Sep-2026

* The Movie Files/Seasons/Episodes Details grids now support hiding columns and highlighting the current row and gridlines, matching the Transcript panel's grid; double-clicking a season in the Details view now opens its episodes, the same as a gallery tile.
* The Movie Files gallery now shows a "not processed" badge on tiles that haven't been scanned yet, matching the existing Episode tiles.
* Fixed clipped description text, a missing right-edge margin, and other layout/spacing issues across the Movie Files, Seasons, and Episode panels.
* The Movie Files/Seasons/Episodes Details grids now show a horizontal scrollbar when their columns don't fit the panel's width, instead of silently clipping.

## 3.0.48.0 — 19-Sep-2026

* The Movie Files/Seasons/Episodes Details view now has a separate Folder column, its own right-click menu matching the gallery view, and columns that size to fit their content instead of stretching with empty space.
* Removed the ability to manually resize the artwork/gallery split in the Movie Files, Seasons, and Episodes panels, since the Large/Small/Details view switcher already covers that need.
* Fixed subtitle downloads occasionally matching the wrong release for your file due to an incorrect moviehash calculation - most likely to affect files read over a network share.
* The subtitle picker now visually highlights results that are a guaranteed frame-accurate match for your file.

## 3.0.47.0 — 19-Sep-2026

* Fixed the Movie File, Season, and Episode thumbnail galleries being clipped by the docked Transcript panel.
* Added a Windows Explorer-style Large Icons / Small Icons / Details view switcher to those galleries - Details shows a table of each item's file name and technical info, with the same right-click menu as an individual thumbnail.
* Fixed the Process All/Strip All buttons being clipped at the top of the Movies and TV Shows lists when the app first starts.
* Fixed the External Subtitles indicator not updating immediately after deleting a subtitle via Manage Subtitles.

## 3.0.46.0 — 18-Sep-2026 to 19-Sep-2026

* Downloaded SDH (hearing-impaired) subtitles now show in the External Subtitles indicator as their own entry, separate from Full or Forced downloads of the same language.
* The External Subtitles indicator now shows a short summary when several languages are present, with the full list in its tooltip.
* Hyperlinks in Settings, About, Credits and the image-selection dialogs are easier to read on the dark background.
* Automatic subtitle downloads now prefer a frame-accurate OpenSubtitles match for your exact file, falling back to frame-rate comparison.
* New **Change Subtitle...** option on movie file and episode right-click menus lets you search OpenSubtitles and pick a result yourself, and fixes a crash when the dialog first opened.

## 3.0.45.0 — 18-Sep-2026

* New optional (off by default) external subtitle downloads from OpenSubtitles for movies and episodes, with a Subtitles settings tab for languages, forced/SDH versions, auto-pick or machine-translation filtering, and where to save them (beside the video, or a shared custom folder as in Kodi).
* New **Manage Subtitles...** option on movie file and episode right-click menus lists every subtitle file for the item and lets you delete one or all.
* The file details view shows external subtitles (downloaded or added by hand) as their own indicator, separate from embedded subtitle tracks.
* Fixed subtitle downloads failing with a JSON error for some titles, and downloads saved with the uploader's release name instead of a `.srt` extension, which hid them from media players and MediaScout.
* Fixed Process running each movie's file-level steps twice, halving Process time on movies and the OpenSubtitles daily download quota each run uses.

## 3.0.44.0 — 17-Sep-2026

* Fixed titles showing "Not Processed", with existing metadata and artwork undetected, when the Save My Movies/Save XBMC-Kodi settings were off; detection now always checks what is on disk, and those settings only control what is written.
* Strip now removes metadata and images whichever format is currently enabled, so it no longer leaves orphaned files behind.
* With no save format enabled, the metadata editor's fields and Save button are disabled instead of silently discarding your changes.
* Episode gallery tiles show a badge on unprocessed episodes.
* Fixed a correct search result further down the list sometimes not being promoted to the top.
* The Transcript Warning indicator now lights up for skipped items, canceled runs and partially fetched metadata.
* New **Fetch All** button for Movies and TV Shows beside Process All and Strip All.
* "All" runs are now labelled as such in the Transcript, each batch starts with a line giving its item count, and message wording is consistent, with item names quoted.
* New Subtitles chip on the Movie File and Episode panels shows each file's embedded subtitle tracks, including forced-only ones; long lists are summarised, with detail in the tooltip.

## 3.0.43.0 — 14-Sep-2026

* Movies can now use TMDB's alternative/regional titles: Process can prompt you to pick one, but it stays silent (auto-picking the best match) unless you uncheck "Auto Select Movie Title" in Settings > Metadata.

## 3.0.42.0 — 14-Sep-2026

* New installs and the built-in presets no longer leave Save Cast Images on despite their descriptions saying cast/crew images are off.
* Movie, show and season backdrops and episode posters now download with no metadata format enabled, so the Organize + Artwork preset delivers what it describes.
* Removed the Metadata tab's "Auto Select Best Match" checkbox, which never controlled anything (Silent Mode does).
* Fixed searching crashing Process/Fetch when a match included an incomplete TMDB or TVDB catalog entry; such entries are now skipped.

## 3.0.41.0 — 09-Sep-2026

* Built-in presets now list from least to most automated, the two metadata-format presets are renamed to the Kodi/XBMC and Emby/Jellyfin/MediaBrowser terms (previously "(NFO)" and "(My Movies)"), and their descriptions, and Full Automation's, are corrected; the Presets description box is also taller.
* A single **Font Size** setting on the General tab replaces the separate Transcript Font Size and Movies/TV Shows Zoom controls.
* Keyboard accessibility pass over every dialog, wizard page and panel: fixed tab-order problems and Alt+key collisions in Settings > General, added missing accelerators, and API key/token fields now accept typing straight after an Alt+key jump.
* Ctrl/Shift-click now works on the Movies and TV Shows lists, so the right-click Process, Fetch, Strip and Reload actions can act on several items.
* Clearer dialog titles: "Process All Movies", "Select Movie Title", "Change Poster"/"Change Backdrop", and "Change Person Image" (it also handles crew).

## 3.0.40.0 — 08-Sep-2026

* Redesigned the Presets settings panel: the preset selector is now a dropdown instead of a list, and its controls are wider and better spaced for readability.
* The Default preset's description now explains it's organize-only, matching the style of the other built-in presets.

## 3.0.39.0 — 08-Sep-2026

* New installs now only rename and relocate files by default — metadata files, image downloads, and Silent Mode all start off until you turn them on yourself.
* Added four built-in presets (Organize + Artwork, two Metadata variants for NFO and My Movies formats, and Full Automation) that progressively ramp up automation, and a "Restore Built-in Presets" button on the Presets settings panel to recreate any of them — including Default — if one is ever deleted, edited, or corrupted.

## 3.0.38.0 — 08-Sep-2026

* Added Presets: save the current set of behavior settings under a name and reload it later, or delete presets you no longer need.
* Added a Start Tab setting to choose whether MediaScout opens on Movies or TV Shows.

## 3.0.37.0 — 08-Sep-2026

* Added a status bar showing Sorted/Unsorted counts for whichever of Movies or TV Shows is open, or Errors/Warnings/Messages counts when the Transcript panel is active.
* TVDB search results now clearly flag a series TheTVDB has no data for, instead of silently failing when you select it.

## 3.0.36.0 — 08-Sep-2026

* Redesigned the Movies, TV Shows, Pause, Resume, Cancel, Cancel All, and taskbar Refresh icons — cleaner and more legible at every size, with the Movies/TV Shows lettering switched from white to black for readability.
* Cancel All now uses a distinct muted red so it's easy to tell apart from Cancel at a glance.
* Fixed the Movies and TV Shows icon lettering rendering too high instead of centered.
* Fixed processing a TV show with several invalid or missing episode files triggering a repeated live TVDB re-check for every one instead of just once per show.

## 3.0.35.0 — 07-Sep-2026

* Redesigned Transcript grid: each row shows its context (Movie/TV Show, item, season, episode, folder, file) as columns that can be shown, hidden and width-locked from the right-click menu, remembered across restarts, with visible gridlines; new installs hide Folder and File.
* Severity and Type are compact icons, and column headers describe themselves on hover.
* The right-click menu matches Visual Studio's Error List: Copy, Copy Row (JSON) and Next/Previous Error.
* New Settings > Transcript export format option (Tab Delimited or JSON) governs Copy, Copy Row and Save.
* Only one Process/Fetch/Strip/Change image action runs at a time, and the relevant buttons grey out while one does.
* Cancel now skips just the current item and continues the batch (Cancel All still stops everything), and Pause/Cancel take effect much sooner.
* Fixed a rare crash saving an episode's poster filename against older XML files.
* The TV Show icon is teal instead of purple, to stand apart from Movies.

## 3.0.34.0 — 01-Sep-2026

* Fixed the floating Transcript panel always rendering above the main window with no way to bring the main window back to front.
* Fixed the Transcript panel's background flashing and showing mismatched colors when switching between docked, floating, and tabbed states.
* Fixed TV Show processing and Strip handling seasons/episodes out of numeric order on shows with 10+ seasons or episodes.
* Strip on a single item now supports Pause/Resume/Cancel/Cancel All instead of running as an uncancellable operation.
* Fixed uneven spacing in wrapped tooltip text.
* Added file-size-on-disk info to the Movie File and TV Episode panels, and episode count/total size to the season list.
* Zoom/font-size for Movies, TV Shows, and Transcript are now set independently instead of sharing one slider.
* Replaced the Transcript's plain-text log with a data grid, with Errors/Warnings/Informational filters and live counts; Save/Clear/Copy to Clipboard moved to a right-click menu.

## 3.0.33.0 — 31-Aug-2026

* Added technical info badges — resolution, video codec, aspect ratio, audio codec, audio channels, and runtime — read directly from each video file, shown on the Movie File and TV Episode panels.
* These values (except runtime, which is display-only) can now be used as File/Folder Naming placeholders.
* This info is cached per file and written into the exported metadata files so Kodi doesn't need to rescan; a new "Fetch Technical Info" setting (on by default) controls whether it's fetched.

## 3.0.32.0 — 31-Aug-2026

* Reorganized Settings: metadata/matching options moved to a new Metadata tab, and Dropbox folder-monitoring settings moved to a new Folder Monitoring tab. The dialog no longer needs scrollbars to show every tab's content.
* Added Alt+letter keyboard shortcuts throughout Settings, and fixed Escape not closing several dialogs (Set Folders, Search Term, image pickers, About, Title Selection).
* Added confirmation prompts before destructive actions that previously had none: removing a folder, deleting a local image, and installing an app update.

## 3.0.31.0 — 30-Aug-2026

* Replaced the Transcript on/off checkbox with a full docking menu (Left/Top/Right/Bottom, Floating, Tabbed, or Hidden) plus a Word Wrap toggle, and added a matching Settings tab for the startup default.
* Fixed the Transcript panel's horizontal scrollbar rendering in the wrong place, and fixed zoom no longer resizing Transcript text.
* Moved Clear/Save Transcript to Tools > Transcript, and added a Copy to Clipboard option there.
* Fixed "Change Poster From File" for TV episodes reporting success even when nothing was extracted, and replaced the underlying frame-extraction engine, which had stopped working against modern video files.
* Added a "Change Backdrop From File" option for Movies.
* Fixed Change/Remove Poster/Backdrop/Banner not refreshing the on-screen image immediately, and fixed a per-file Backdrop change silently overwriting the movie's shared Gallery backdrop.

## 3.0.30.0 — 29-Aug-2026

* Added a Help > Credits > "Metadata Services..." dialog showing each of TMDB/TVDB's API version, the version MediaScout was built against, and a live, refreshable check of each provider's currently published API version.

## 3.0.29.0 — 28-Aug-2026

* Fixed Change Actor Image / Strip Actor Thumb crashing on a cast/crew name containing a character illegal in a Windows filename.
* The Movie/TV Show Detail panel now updates live as Process saves each item's metadata — posters, backdrops, and cast/crew images appear as they're downloaded instead of only after the whole run finishes.
* Added a right-click "Open In TMDb"/"Open In TVDb" option to Search Results rows.

## 3.0.28.0 — 27-Aug-2026

* New TV Shows Crew tab and download toggle (sourced from TMDB), which also fills `tvshow.nfo`'s Director/Writer fields where available; Movie cast and crew image downloads can be toggled independently.
* Fixed Process crashing on a cast or crew name containing a character illegal in Windows filenames, and the same person appearing several times when credited for more than one job.
* Selecting a title with a large cast no longer freezes the UI; images load progressively in the background.
* Fixed processing with both XBMC and My Movies formats enabled downloading every image twice.
* The Movie File, Season and Episode panels gain breadcrumbs (for example "Show Name (Year) > Season Name").
* Fixed the DropBox folder path watching the old folder after a change, the backdrop picker's "No Posters Found" wording, multi-select TV Strip not pausing or canceling, and "Download All" in Change Actor Image silently doing nothing for TV actors (now disabled there).
* New Clear Transcript and Word Wrap options on the Transcript pane.

## 3.0.27.0 — 25-Aug-2026

* Fixed Settings > General's "Valid Filename Replace Char" getting corrupted on restart when set to a space; the field is now limited to one character and shows the character's name (e.g. "(Space)") next to it.
* Fixed a crash when clearing the TV Season/Episode Zero Pad fields.

## 3.0.26.0 — 24-Aug-2026

* Removed TheTVDB API v3 support — TVDB v4 is now the only TVDB integration.
* Simplified Settings > Service Authentication: TMDB, TVDB, and OpenSubtitles key fields now share a single "Show keys" toggle and "Restart Now" button.
* Text fields across the app are now vertically centered instead of pinned to the top.

## 3.0.25.0 — 24-Aug-2026

* Fixed TVDB/TMDB series and episode text sometimes showing in the wrong language even with a Settings language configured.
* Fixed TVDB v4 episode thumbnails failing to download for shows whose episode images come back as relative paths.
* Poster, backdrop, banner, and actor/crew thumbnails now show a hover-to-enlarge preview everywhere they appear, not just the movie/TV detail views.

## 3.0.24.0 — 19-Aug-2026

* TVDB search now also matches a series' known aliases/translated names, not just its title, so foreign-language originals and remakes rank correctly.
* Added an optional TVDB ID/Slug (or TMDB ID) field to the search dialog for jumping straight to a known match.
* Poster/backdrop/banner selection now prefers your configured language, then textless/original art, then highest-rated, for both automatic downloads and the manual pickers.

## 3.0.23.0 — 19-Aug-2026

* Fixed the Settings > Language preference requiring a restart and not actually affecting TVDB requests; language is now resolved fresh on every request.
* Fixed reprocessing a movie or TV episode to a different match not overwriting a stale NFO/XML file when "Overwrite Files" was off.

## 3.0.22.0 — 18-Aug-2026

* Fixed reprocessing a Movie, TV Show, or Season to a different match leaving stale poster/backdrop/banner artwork and thumbnails behind.
* Strip's cleanup of leftover artwork variants and orphaned thumbnails is now opt-in "Deep Strip" (hold Ctrl while clicking Strip or Strip All); a plain click keeps Strip's narrower original behavior.
* Fixed a rare bug where two video files renaming to the same computed filename could cause one to silently overwrite and delete the other.
* Fixed Settings dialog changes (including the new API key fields) not being saved to the version-independent settings backup, which could cause them to be silently lost on the next update.

## 3.0.21.0 — 18-Aug-2026

* Added a View > Status Bar menu item to toggle the status bar's visibility.
* Fixed Pause/Resume/Cancel messages blending in with normal log lines, and cancelling a paused operation being misreported as an error.
* Visual polish to the resume button and to backdrop/poster centering in the Movie, TV Show, and Season detail views.

## 3.0.20.0 — 17-Aug-2026

* Fixed Pause, Cancel, and Cancel All having no effect during bulk actor image (and extra poster/backdrop/banner) downloads.
* Added persistent daily-rolling log files under `%APPDATA%\MediaScout\Logs` (14-day retention), now also capturing unhandled crashes instead of the app failing silently.
* Fixed several places that silently swallowed failures instead of surfacing them.

## 3.0.19.0 — 17-Aug-2026

* Fixed a crash when a TV show or movie has no genre or studio/network data.
* Moved the gallery zoom control to a new always-visible bottom status bar, so hiding the Transcript pane no longer removes the only way to change zoom.

## 3.0.18.0 — 16-Aug-2026

* Fixed long-running TV series still missing seasons for users upgrading from before the 3.0.17.0 pagination fix.
* Fixed the library list not updating when processing moved a file into another item's folder, or emptied one out.

## 3.0.17.0 — 16-Aug-2026

* Fixed year-numbered/long-running TV series silently missing seasons past TheTVDB's 500-episode page limit.
* Added season-level banner artwork support, with automatic fetching during Process and cleanup during Strip.
* Fixed a batch-processing bug where processing multiple shows or seasons in one run could reuse the first item's artwork for the rest.

## 3.0.16.0 — 16-Aug-2026

* Fixed "Reload" on a movie or TV show not picking up a folder rename done by processing.
* Fixed several related sync bugs: batch Process could crash on a merged item, some panels didn't refresh after a rename, and Strip on an "Unsorted" collection could show a confusing extra dialog or strip the wrong item.
* Fixed processing a single file inside an already-sorted movie corrupting its stored folder path.
* Added a Help > What's New menu item linking to the release notes.

## 3.0.15.0 — 15-Aug-2026

* Added a Service Authentication tab to Settings (with a first-run wizard step) for configuring TMDB/TVDB/OpenSubtitles API credentials in-app.
* Fixed two settings-persistence bugs that could silently discard settings or reset them after a future app rename.
* Unified the movie/TV search results dialog layout.
* Fixed the default search-term filter not stripping underscores from folder names.

## 3.0.14.0 — 15-Aug-2026

* Minor layout sizing improvements to the Settings dialog and main window.

## 3.0.13.0 — 14-Aug-2026

* Fixed the Cancel/Cancel All bar, which had stopped appearing and wasn't wired up.
* Fixed Pause/Resume to work reliably across every Fetch/Process/Strip operation (previously it only worked as a taskbar thumbnail button), and added a matching in-window button and taskbar right-click menu entry.
* Fixed the taskbar right-click menu showing wrong icons and failing to respond to clicks.
* Redrew the taskbar/app icon set as sharp vector art, with a distinct Cancel All icon.

## 3.0.12.0 — 14-Aug-2026

* Rebuilt the Settings dialog's category switcher as a real vertical tab strip, removing a vertical scrollbar.
* Added a View > Transcript menu item to show/hide the bottom dock panel (previously unrecoverable once dismissed), and renamed "Log" to "Transcript" throughout the app.
* Added a Help > Report a Bug / Suggest a Feature link to the public MediaScout-feedback repo.
* Fixed several low-contrast/invisible UI elements (menu separators, list rows, the cache location box) and several About dialog layout issues (clipped text, a stray gap, off-center attribution).

## 3.0.11.0 — 14-Aug-2026

* Removed the long-dead Sublight subtitle-download integration; laid groundwork for an OpenSubtitles.com-backed replacement (no subtitle UI yet).
* Refreshed branding and legal details: updated player references (Kodi/XBMC, Emby/Jellyfin/MediaBrowser), corrected copyright/authorship, and replaced the license with PolyForm Strict License 1.0.0.
* Fixed the About dialog's version number being unreadable.

## 3.0.10.0 — 10-Aug-2026

* Tightened the main menu bar and detail panel layouts — Rating/First Aired moved onto the title row, with a Save button that stays anchored to the right edge.
* Evenly spaced Backdrop/Banner/Poster images across all detail panels.

## 3.0.9.0 — 10-Aug-2026

* Added in-app update checking (Help > Check for Updates, plus an optional automatic check on startup).
* Added a Help > Credits dialog with TMDB/TheTVDB attribution, plus a matching website page.

## 3.0.8.0 — 11-Jul-2026 to 08-Aug-2026

Work resumed on MediaScout in July 2026 after a long hiatus, picking up the [3.0.6.0 baseline](#baseline--3060--20-oct-2022) and modernizing it end to end.

### Modernized foundation

* Rebuilt the metadata backend for TMDB and TVDB, including full TVDB v4 support, improving match accuracy and reliability.
* Restored on-disk response caching for TMDB/TVDB lookups, improving performance.

### Installation & reliability

* Added a proper installer/updater, replacing the old, stale setup project.
* Fixed a bug where user settings were silently lost every time the app version changed.
* Fixed several crash-on-launch and crash-on-open issues across dialogs (actor image, TV banner, "Process All Movies", and others).

### Redesigned settings experience

* Replaced the old, cluttered Options tab with a dedicated Tools > Settings dialog and a proper menu bar.
* Expanded Settings with folder-list refresh, cache statistics, and a Subtitles panel, plus tooltips explaining each option.
* Added an optional setting to prefix new log messages with a timestamp.
* Removed the legacy "Enable Glass Frame" feature, since the underlying OS capability has been gone since Windows 8.

### Visual overhaul

* Adopted a new, consistent dark theme across the whole app.
* Made the Log/Transcript panel dockable and detachable, alongside the Movies/TV panels.
* Replaced blurry icons with crisp vector equivalents, and fixed a long tail of invisible, clipped, or misaligned controls introduced by the redesign.

### Metadata accuracy fixes

* Fixed TV show ratings always displaying as 0.
* Fixed incorrect Movie NFO director/writer fields and TV NFO actor list output.
* Fixed genre list rendering and a TV genre delimiter mismatch that corrupted saved genre data.
* Scoped "Open In Explorer" for actors to the correct local `.actors` image folder.

## Baseline — 3.0.6.0 — 20-Oct-2022

The version MediaScout was left at before the 2026 restart. A working WPF desktop app that scanned Movies/TV folders, looked up metadata from TMDB and TVDB (v1/v3 era APIs) through the original `MediaScout.Providers.*` layer, downloaded artwork, and wrote it all back out as Kodi-style `.nfo` and My Movies/TheTVDB-style `.xml` sidecar files — built on an older, mixed .NET Framework/.NET Core setup with no automated tests, no installer, and pre-WPF-UI hand-rolled styling. Everything under 3.0.8.0 above builds directly on top of this.
