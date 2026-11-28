# TMDB API Notes

## Documentation

* Getting started: https://developer.themoviedb.org/docs/getting-started
* API v3 reference (endpoint list): https://developer.themoviedb.org/reference/intro/getting-started
* Authentication (`api_key` query param vs `Bearer` access token): https://developer.themoviedb.org/docs/authentication-application
* Images (building full poster/backdrop URLs via `/configuration`): https://developer.themoviedb.org/docs/image-basics

## Notes

* `TMDBMetadataService` (v3) authenticates via a Bearer token read from
  `Services:TMDBServiceSettingsV3:AuthToken` config; no other key is needed — see the
  Authentication link above and `CLAUDE.md`.
* Image paths (`PosterPath`/`BackdropPath`/`ProfilePath`/`LogoPath`/`StillPath`) are completed
  into full `original`-size URLs automatically when `TMDBMetadataServiceOptions.AutoCompleteImagePaths`
  is `true` (the default) — see `Extensions/ImagePathExtensions.cs`.

## v4 (Lists)

TMDB's v4 API is almost entirely about custom **Lists** plus its own 3-legged, per-user auth
flow. `MediaScout.MetadataService.TMDB.v4.TMDBMetadataServiceV4` (registered via
`AddTMDBMetadataServiceV4(...)`) wraps it:

* Auth flow: https://developer.themoviedb.org/v4/reference/auth-create-request-token,
  `.../auth-create-access-token`, `.../auth-delete-access-token`.
* Lists: https://developer.themoviedb.org/v4/reference/list-create, `list-details`, `list-update`,
  `list-delete`, `list-add-items`, `list-remove-items`, `list-clear`, `list-item-status`.
* An account's own lists: https://developer.themoviedb.org/v4/reference/account-lists.

**Auth token reuse, not duplication**: TMDB documents its v4 "read access token" as the same
token that authenticates v3 Bearer calls, so `TMDBMetadataServiceV4` reads the identical
`Services:TMDBServiceSettingsV3:AuthToken` config value v3 already uses — no second secret to
configure. That static token is enough for every *read* endpoint above. List *writes*
(create/update/delete a list, add/remove/clear items) require a separate **user access token**
tied to a specific TMDB account, obtained via the auth flow (request token → user approves it in
a browser at `https://www.themoviedb.org/auth/access?request_token=...` → exchange for an access
token) and handed to the service via `SetUserAccessToken(accessToken, accountId)`. This library
does not drive the browser-approval step or persist the resulting token across app restarts —
that's left to whatever eventually consumes this service.

Nothing in MediaScout currently registers `AddTMDBMetadataServiceV4` — it exists as a library
capability with its own offline tests, not yet consumed by the shipping app or `ServiceTestWpfApp`.
