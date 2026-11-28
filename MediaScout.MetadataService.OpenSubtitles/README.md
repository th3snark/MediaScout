# OpenSubtitles API Notes

## Documentation

* REST API v1 docs: https://opensubtitles.stoplight.io/docs/opensubtitles-api
* Base address: `https://api.opensubtitles.com/api/v1/` (`OpenSubtitlesMetadataServiceOptions.BaseAddress`).

## Auth model

* `Api-Key` header is sent on **every** request (set once in
  `DependencyInjection/IServiceCollectionExtensions.cs`), unlike TMDB/TVDB's bearer-only pattern.
* `Bearer <token>` is added only after `LoginAsync(username, password)` succeeds (or is refreshed
  on a 401 via `RefreshTokenAsync`) — anonymous/API-key-only usage never sends one.
* `/login`'s response can carry a different `base_url` (e.g. `vip-api.opensubtitles.com`) that the
  client switches to for the rest of the session — see `OpenSubtitlesMetadataServiceContext.BaseUrlOverride`.

## Endpoints wrapped

* `POST /login`, `DELETE /logout`
* `GET /subtitles` (search), `POST /download`
* `GET /infos/user` (account level, download quota)
* `GET /discover/popular`, `/discover/latest`, `/discover/most_downloaded` — these return the same
  JSON:API-style shape as `/subtitles` search, so they're exposed as `Task<SubtitleSearchResponse>`
  rather than introducing parallel DTOs.
* `GET /subtitles/{id}/comments`
* `GET /infos/languages`, `GET /infos/formats` — near-static reference data, cached like ordinary
  search results.
* `GET /features` — title lookup, distinct from subtitle search.

**Deliberately not wrapped**: `POST /subtitles` (upload) and `PATCH /subtitles/{id}` (edit) —
these are subtitle-*contribution* endpoints (uploading subtitle file content, accepting
OpenSubtitles' contributor terms) that don't fit a metadata-*consuming* app the way the rest of
this surface does.
