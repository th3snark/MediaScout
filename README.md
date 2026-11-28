# MediaScout

MediaScout is a Windows-only WPF application for building and maintaining a local media library. Point it at your Movies and TV Shows folders and it will:

* Scan the folder tree for video files and group them into movies, TV shows, seasons, and episodes.
* Look up rich metadata (titles, overviews, cast/crew, genres, ratings, air dates, etc.) from [TheMovieDB (TMDB)](https://www.themoviedb.org/) and [TheTVDB](https://thetvdb.com/).
* Download posters, backdrops, banners, and actor photos for each title.
* Write that metadata back out to disk as sidecar `.nfo`/`.xml` files and images, next to your media, so other home-theater and media-server applications can display it without needing their own internet lookups.

The `Scouts` (`MovieScout`, `TVScout`) drive this process: they resolve a movie or TV show against TMDB/TVDB, fetch images via `ImageDownloadHelper`, and then serialize the result through the `MovieXML`/`TVShowXML`/`EpisodeXML` and `MovieNFO`/`TVShowNFO`/`EpisodeNFO` models.

* User config is stored in `%LOCALAPPDATA%\MediaScout` and is automatically backed up to `%APPDATA%\MediaScout\Settings`, so settings survive app updates instead of resetting.
* Application cache is stored in `%APPDATA%\MediaScout\Cache`, presets in `%APPDATA%\MediaScout\Presets`, and the application log in `%APPDATA%\MediaScout\Logs`.
* MediaScout ships as a self-updating [Velopack](https://velopack.io/)-based installer.
* MediaScout is free to use, with every feature, whether or not you support it. If it is useful to you, you can [support its development](https://buymeacoffee.com/th3snark); it is a voluntary tip and nothing is given in return.

## Before you start

MediaScout renames and moves files and folders to match your naming settings, so a wrong setting or a wrong match, run over a whole library with Process All, can change a lot of names at once. It is built to keep that safe. It never overwrites or deletes a video file; a name clash gets a numbered name such as "Movie #2" instead. Merging folders never overwrites anything. Strip asks first, and it removes only metadata and artwork, never videos. Anything Strip, a re-match, the Remove and Delete buttons for artwork or the subtitle manager removes goes to the Recycle Bin, so you can restore it; network shares have no Recycle Bin, so artwork or metadata removed there can't be restored that way. File renames and moves are recorded in the transcript. There is no undo, so try a new setup on one title or a small copy first, check the example names in Settings, and keep a backup of anything you can't replace.

## Metadata files MediaScout writes

MediaScout writes metadata files only in the formats ticked under **Tools > Settings > Metadata**: **Kodi** (`.nfo` files) and **Emby/Jellyfin** (`.xml` files). Both are off by default, so a new install only renames and organises; tick one or both there, or open one of the built-in "Metadata" presets.

For every movie folder:

| File | Written for |
| --- | --- |
| `movie.nfo` | Kodi (Kodi/XBMC NFO) |
| `mymovies.xml` | Emby/Jellyfin (My Movies / Media Browser XML) |

For every TV show folder:

| File | Written for |
| --- | --- |
| `tvshow.nfo` | Kodi (Kodi/XBMC NFO) |
| `series.xml` | Emby/Jellyfin (TheTVDB-style XML) |

And for every episode:

| File | Written for |
| --- | --- |
| `<episode>.nfo`, beside the video file | Kodi (Kodi/XBMC NFO) |
| `metadata\<episode>.xml`, in the season folder | Emby/Jellyfin (TheTVDB-style XML) |

Ticking both writes an `.nfo` and an `.xml` per title, so a single MediaScout-managed library folder can be picked up natively by either family of media-center software below, without any conversion step.

### `.nfo` files — Kodi (formerly XBMC)

The `.nfo` sidecar format was created by [XBMC](https://en.wikipedia.org/wiki/Kodi_(software)) (renamed **Kodi** in 2014) as a way to supply a media item's metadata locally instead of relying on Kodi's online scrapers every time the library is scanned. It's a plain XML file with a root element named after the media type (`<movie>`, `<tvshow>`, `<episodedetails>`, ...) and is still Kodi's officially documented local-metadata format today. Emby and Jellyfin read it natively, and Kodi-based systems such as LibreELEC, OSMC and CoreELEC read it as Kodi does. Plex reads it through its NFO agent (Plex Media Server 1.43.1 or newer): choose "Plex NFO Movie" or "Plex NFO Series" as the agent when you create or edit a library.

MediaScout's `MovieNFO`, `TVShowNFO`, and `EpisodeNFO` models (`MediaScout/Models/NFO/`) implement this schema. They write the newer `<uniqueid>` (TMDB or TheTVDB, plus IMDb), `<ratings>` and, for movies, `<premiered>` tags beside the older `<id>`, `<rating>` and `<year>`, because Plex's NFO agent and current Kodi read the newer ones, and they give each genre, studio, director and writer a tag of its own. The current, actively-maintained documentation lives at:

* [NFO files](https://kodi.wiki/view/NFO_files) — Official Kodi Wiki (overview, encoding, general structure)
* [NFO files/Movies](https://kodi.wiki/view/NFO_files/Movies) — Official Kodi Wiki
* [NFO files/TV shows](https://kodi.wiki/view/NFO_files/TV_shows) — Official Kodi Wiki
* [NFO files/Episodes](https://kodi.wiki/view/NFO_files/Episodes) — Official Kodi Wiki
* [Using NFO Metadata Files with Plex](https://support.plex.tv/articles/using-nfo-metadata-files-with-plex/) — Plex Support (the NFO agent, the tags it reads and its limits)

### `mymovies.xml` — My Movies / Media Browser (Emby/Jellyfin)

[My Movies for Windows Media Center](https://www.mymovies.dk/products/windows-media-center.aspx) was a movie/TV collection manager and Windows Media Center front-end from My Movies AB. It stored each title's metadata as an unencrypted `mymovies.xml` file next to the video, plus a shared `ImagesByName` folder of actor/director photos (`ImagesByName\<Person Name>\folder.jpg`) — both conventions MediaScout's `PersonXML.GetMyMoviesDirectory()`/`GetMyMoviesFileName()` and the `ImagesByNameLocation` setting deliberately mirror.

[Media Browser](https://en.wikipedia.org/wiki/MediaBrowser) (the Windows Media Center plugin that later became **Emby**, and whose open-source continuation lives on today as **[Jellyfin](https://jellyfin.org/)**) originally read that same `mymovies.xml` file for interoperability. When My Movies started encrypting `mymovies.xml` in its v4.02 release (December 2011), Media Browser forked its own compatible-but-independent `movie.xml` format, closely modeled on the last unencrypted `mymovies.xml` schema. MediaScout's `MovieXML` model (`MediaScout/Models/XML/MovieXML.cs`) carries a source comment crediting Media Browser's saver code for its field layout, while still writing to the original `mymovies.xml` filename for maximum compatibility with both lineages:

* [My Movies for Windows Media Center](https://www.mymovies.dk/products/windows-media-center.aspx) — official product page
* [MyMovies format & ImagesByName convention](https://wiki.jriver.com/index.php/MyMovies) — community documentation (JRiver Wiki)
* [My Movies Encrypts MyMovies.xml File, Causes Issues With Media Browser](http://www.mediasmartserver.net/2011/12/28/my-movies-encrypts-mymovies-xml-file-causes-issues-with-media-browser/) — history of the mymovies.xml → movie.xml fork
* Media Browser's original saver code the field layout was modeled on (`MediaBrowser.Providers/Savers/XmlSaverHelpers.cs`, referenced directly in `MovieXML.cs`) has since moved as the project evolved into Emby and then Jellyfin; the modern equivalent lives in [jellyfin/jellyfin](https://github.com/jellyfin/jellyfin) under `MediaBrowser.LocalMetadata/Savers/`

### `series.xml` / episode `.xml` — TheTVDB

[TheTVDB](https://thetvdb.com/) is a community-maintained TV episode guide and metadata database. Its original v1 XML API returned series and episode records using field names like `SeriesName`, `IMDB_ID`, `FirstAired`, `ContentRating`, and `zap2it_id` (a US TV-listings/EPG identifier) — the same fields MediaScout's `TVShowXML` and `EpisodeXML` models (`MediaScout/Models/XML/TVShowXML.cs`, `EpisodeXML.cs`) use. XBMC's own TheTVDB scraper cached this data locally in the show's folder as `series.xml`, which is where the filename and schema MediaScout writes originate — the same on-disk convention used by numerous other Kodi/XBMC-era scrapers and media managers built around TheTVDB's data:

* [Add-on:The TVDB](https://kodi.wiki/view/Add-on:The_TVDB) — Official Kodi Wiki, Kodi's bundled TheTVDB scraper
* [TheTVDB.com](https://thetvdb.com/) — official site (the v1 API this schema is based on has since been retired in favor of TheTVDB's v4 API)

## Testing and player support

Most testing is done with Kodi, which the author uses. Support for Plex, Emby, Jellyfin and My Movies is written against their published documentation, so it has been tested only lightly there. Bug reports, issues and suggestions for improvement are very welcome: use **Help > Report a Bug / Suggest a Feature** in MediaScout, or the [feedback page](https://github.com/th3snark/MediaScout/issues/new/choose).

## Trademarks

Kodi, LibreELEC, OSMC, CoreELEC, Plex, Emby, Jellyfin, My Movies, Media Browser and XBMC are named only to say which players can read the files MediaScout writes. MediaScout is not affiliated with, endorsed by or sponsored by any of them, and their names belong to their owners.

## How it is made

MediaScout is written and maintained by its author with the help of an AI coding assistant, [Claude Code](https://www.anthropic.com/claude-code) by Anthropic. The author directs the work, reviews the changes and is responsible for the result.

## Thanks

Thanks to `docic83` for beta testing MediaScout and for most of the feedback reports, which have made it better.

## License

MediaScout is free to use under the PolyForm Strict License 1.0.0; the original TV Scout project it grew from is credited in the notices. See [LICENSE](LICENSE) and the [License page](https://mediascout.e2e4.co.uk/license/). The source is shared for reading only, and outside contributions are not accepted; bug reports and ideas go to the [issue tracker](https://github.com/th3snark/MediaScout/issues).
