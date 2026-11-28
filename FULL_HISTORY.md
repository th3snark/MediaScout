# Full History

MediaScout's complete story spans two very different lives, on two different hosting platforms, under two related names, across more than sixteen years. This document is the single top-level timeline that ties both lives together. It does not repeat either of its two source documents in detail — it summarizes and links out to them instead:

- **[`ORIGINS.md`](ORIGINS.md)** — the deep dive into the project's pre-2020 life as **TV Scout**/**MediaScout** on Microsoft's CodePlex (~2008–2017): the archived CodePlex team rosters, the evidence still sitting in this codebase today, the open questions, and every source used to reconstruct it.
- **[`RELEASE_NOTES.md`](RELEASE_NOTES.md)** — the day-to-day changelog of everything built since the July 2026 restart, grouped by `AssemblyVersion`.

## The short version

| Period | What happened | Detail |
|---|---|---|
| ~2008 – Nov 2017 | **TV Scout**, then **MediaScout**, lives and is actively developed on CodePlex by a rotating open-source team (`aeoth`, `FreQi`, and a couple dozen others over the years). | [`ORIGINS.md`](ORIGINS.md) |
| Nov 2017 – Aug 2020 | CodePlex goes read-only (27-Nov-2017) and the project's public trail goes cold. `th3snark` had already been following the project on CodePlex since 8-Jun-2015. | [`ORIGINS.md`](ORIGINS.md), below |
| 13-Aug-2020 – 4-Oct-2020 | The codebase resurfaces on GitHub under `th3snark`, followed immediately by a 45-commit burst of active development. | below |
| 15-May-2021 – 20-Oct-2022 | Sporadic, low-frequency maintenance — 4 commits over 17 months, ending at what `RELEASE_NOTES.md` calls the 3.0.6.0 baseline. | below, [`RELEASE_NOTES.md`](RELEASE_NOTES.md#baseline--3060--20-oct-2022) |
| 20-Oct-2022 – 11-Jul-2026 | The project sits untouched for roughly 3 years 9 months — the longest gap in its GitHub-era history. | below |
| 11-Jul-2026 – present | A full modernization restart: new metadata-service architecture, real installer, settings fix, WPF-UI theming pass, and a public download website. | below, [`RELEASE_NOTES.md`](RELEASE_NOTES.md) |

## The CodePlex era (~2008 – Nov 2017)

TV Scout began on CodePlex under coordinator `aeoth` by April 2009 (and possibly earlier), was renamed MediaScout and added movie support around 2010, and accumulated a real open-source contributor base — coordinators, developers, and wiki editors — before CodePlex itself wound down in 2017. Full detail, including the archived team rosters, the 2013 "V3_R3 (Reloaded)" document, and everything still traceable in today's codebase, is in [`ORIGINS.md`](ORIGINS.md); it isn't repeated here.

## The gap (Nov 2017 – Aug 2020)

CodePlex went fully read-only on 27-Nov-2017 and was decommissioned entirely by Microsoft in 2021 — by which point `tvscout.codeplex.com` and `mediascout.codeplex.com` no longer resolved at all. `th3snark`'s CodePlex account had been a *follower* of the project since 8-Jun-2015, over five years before any GitHub activity, but nothing found so far records exactly how or when the source itself changed hands (see the open questions in [`ORIGINS.md`](ORIGINS.md)).

## The GitHub era (2020 – present)

### First burst — 13-Aug-2020 to 4-Oct-2020 (45 commits)

The codebase lands on GitHub as a brand-new git history: commit `f59798a` ("Add .gitignore and .gitattributes.") followed immediately by `d77dda4` ("Add project files."), which drops in the entire pre-existing TV Scout/MediaScout codebase in one shot — NFO/XML models, Sublight subtitle integration, and all. A seven-week burst of active development follows: a new TMDB service and utility application, a from-scratch TVDB v3 implementation (login, JWT caching via Polly, TV series/episode support), UI work (busy indicators, splitters, tooltip image resolution, first-run wizard dialogs), a migration of the util project to .NET Core, and a major refactor of the data access layer, ending at `f63a865` ("Tidy GUITypes, getting ready for rename to ViewModels") on 4-Oct-2020.

### Quiet maintenance — 15-May-2021 to 20-Oct-2022 (4 commits)

Activity drops sharply to occasional check-ins: a major services/test-app refactor introducing a `BasicTest` project and migrating to .NET User Secrets (`5252eea`, 15-May-2021), a work-in-progress commit (23-Jul-2021), a NuGet package update (13-Aug-2021), and finally `529f833` ("Update projects") on 20-Oct-2022 — the commit `RELEASE_NOTES.md` designates the **3.0.6.0 baseline**: a working WPF app on a mixed .NET Framework/.NET Core setup, no automated tests, no installer, pre-WPF-UI hand-rolled styling.

### The hiatus — 20-Oct-2022 to 11-Jul-2026

No commits for roughly **3 years 9 months** — by far the longest gap in the project's GitHub-era history, and longer than the entire "first burst + quiet maintenance" period combined. The project sat exactly at the 3.0.6.0 baseline the whole time.

### The 2026 restart — 11-Jul-2026 to present (86 commits so far)

Work resumes at `6bd7464` ("Add CLAUDE.md documenting repo architecture and build commands") on 11-Jul-2026 and continues at high intensity through this writing, modernizing the app end to end: every project retargeted to `net10.0`/`net10.0-windows`; the old provider-pattern metadata layer replaced by a new DI-based `MediaScout.MetadataService.*` architecture with full async/await, offline unit tests, and live smoke tests; a real Velopack-based installer replacing the stale `MediaScoutSetup.vdproj`; a settings-loss bug fix so user configuration survives version upgrades; a full WPF-UI theming pass with a dockable/detachable log panel via AvalonDock; a redesigned Settings experience; and a public marketing/download website (`website/`) with its own release-publishing CI. Full day-to-day detail, grouped by version, is in [`RELEASE_NOTES.md`](RELEASE_NOTES.md) — not repeated here.

## Sources

- [`ORIGINS.md`](ORIGINS.md) — the CodePlex-era research and its own source list (Wayback Machine captures, repo-internal evidence, secondary web sources).
- [`RELEASE_NOTES.md`](RELEASE_NOTES.md) — the versioned changelog for everything since the July 2026 restart.
- `git log --all --reverse --date=short` against this repository — the source for every date, commit hash, and commit-count figure in the GitHub-era sections above.
