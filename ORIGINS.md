# Origins

This document covers the history of the MediaScout project **prior to 13-Aug-2020** — the point at which work resumed on the much older open-source codebase. It records what can still be verified about who originally built it and when, pieced together from the old code itself and the public web, since no formal attribution had survived until now.

**Scope:** this document stops at the point `th3snark` started working on the project. A companion document has also been written that builds on it covering the complete history — this pre-history plus everything that's happened since, including the modernization work still ongoing today.

**Confidence levels used below:** claims sourced directly from this repo's git history or files are marked **(repo)** and are as solid as the bytes themselves. Claims sourced from an actual archived CodePlex page (Wayback Machine capture) are marked **(archive)** — this is primary-source data, as authoritative as it gets short of the live site. Claims sourced from live web search are marked **(web)** — useful corroboration, but resting on secondary sources (forum posts, software directories, summarized search results) rather than a primary page.

## TL;DR

- MediaScout began life as **TV Scout**, an open-source metadata fetcher for XBMC/Media Browser, hosted on Microsoft's **CodePlex** at `tvscout.codeplex.com`. **(repo, web, archive)**
- The earliest team snapshot found, from **April 2009**, shows CodePlex user **`aeoth`** as the project's sole Coordinator, with `FreQi` as just one of five Developers at the time. By a **November 2017** snapshot, `aeoth` and the other four 2009 developers are gone entirely and `FreQi` has become Coordinator — the one person confirmed present at both ends of the project's near-decade on CodePlex. **(archive)**
- It was later renamed/expanded to **MediaScout**, and added movie support alongside TV. Its own `AssemblyCopyright` reads `"Copyright © MediaScout 2010"`, and public sightings of it in HTPC forums start in 2010; CodePlex coordinator `krishmav` joined 19-Jul-2010, around the same time. **(repo, web, archive)**
- Over 2010–2013 the project accumulated a real open-source team: 2 coordinators, at least 2 people explicitly listed as "Developers," and 13 people listed as "Editors" (wiki/docs-level contributors), per an archived CodePlex team roster from November 2017 — see [the full roster below](#the-codeplex-team-roster-primary-source). **(archive)**
- A document left in this repo's earliest commit, written in November 2013 by someone using the app at the time, compares two internal builds ("V3_R3 (Reloaded)" vs "V3_R4"). Its author is not named here and is not on the CodePlex team roster below. **(repo)**
- **`th3snark`'s own CodePlex account (username `thesnark`) was already following the project as of 8-Jun-2015** — over five years before pushing it to GitHub in August 2020. This closes one of the open questions from the first pass of this research: `th3snark` wasn't a stranger who found an orphaned codebase, but a long-time follower of the original project. **(archive)**
- CodePlex went read-only in November 2017, ending the project's public life at that address. **(web)**

## Timeline

| Date | Event | Confidence |
|---|---|---|
| ~2008 | A project called **TV Scout** is released on CodePlex (`tvscout.codeplex.com`), reportedly starting around version 0.8. Metadata fetcher for TV shows only, targeting the Media Browser / VideoBrowser plugin for Windows Media Center, using TheTVDB. | web (secondary) |
| 18-Sep-2008 | `FreQi` joins the TVScout CodePlex project (per their "member since" date on the later 2017 snapshot below) — the earliest hard-dated individual join found anywhere for this project. | archive |
| **4-Apr-2009** | Earliest actual team **snapshot** found: `aeoth` is the project's sole **Coordinator**; `billsecond`, `dlavey`, `fraveu`, `FreQi`, and `jmanghera` are listed as **Developers**. Project is still branded **TVScout** at this point, on CodePlex's original `ASP.NET` WebForms UI (`/People/ProjectPeople.aspx`) rather than the later `/team/view` page. A "Releases" tab already links to a specific `ReleaseId`, so at least one release existed by this date. | **archive** |
| 24-Sep-2010 | `seufert` joins as an Editor — the earliest of the "Editors" cohort found. | archive |
| 2010 | The project is rebranded **MediaScout**, gains movie support (via the TMDB provider) alongside TV. The assembly copyright baked into the app becomes `"Copyright © MediaScout 2010"` — still present, unedited, in `Solution Items/CommonInfo.cs` up until this repo's 2026 work touched it. Public forum mentions of MediaScout begin appearing (e.g. an AVForums HTPC thread from September 2010). | repo + web |
| 19-Jul-2010 | `krishmav` joins as the project's second **Coordinator**. | archive |
| 2010–2012 | Multiple "MediaScout 3.0 Preview" builds are released via CodePlex/ClickOnce (e.g. a "Preview 4" reportedly dated January 2011). Ten more Editors join across this window (see [full roster](#the-codeplex-team-roster-primary-source)). A Kodi community forum thread ("MediaScout - Media Manager Metadata Fetcher for XBMC and MediaBrowser") documents the tool in active use. | web (secondary) + archive |
| Sep 2013 | **`airwalker08`** (26-Sep) and **`rhelliwell`** (30-Sep) join as the project's only two people explicitly listed under the **"Developers"** role (distinct from the wiki/docs-focused "Editors"). Their join dates land weeks before the 2013 document below. | archive |
| 13–14 Nov 2013 | A Word document, `archive/MediaScout - Differences.docx` (carried over unchanged from the very first commit; removed from the tree 24-Aug-2026 once its content was confirmed obsolete, but recoverable via git history), compares two internal builds: **"V3_R3 (Reloaded)"** vs **"V3_R4"**. Its author is not named here. | repo |
| ~2013 | The solution carries Visual Studio 2013-era artifacts (`MediaScout.sln` header, `BuildProcessTemplates/*.xaml` — default Team Foundation Server 2013 build process templates, unused and removed in Nov 2026 but recoverable via git history), consistent with CodePlex's later TFS-backed hosting option and a mid-2010s active-development period. | repo |
| Dec 2013 – Nov 2015 | Several people follow the project without joining the contributor roster, among them (8-Jun-2015) **`thesnark`**, the account of `th3snark`. | archive |
| 8-Nov-2017 | The Wayback Machine capture this section is based on is taken. The project's live CodePlex page still describes it as actively looking for a "C# dev and WPF Experts," and a site-wide banner already reads *"CodePlex is going read-only starting November 27th."* | archive |
| 27-Nov-2017 | CodePlex goes fully read-only, per the site's own banner captured above — the last confirmed event in the project's life before `th3snark` picked it up (see the companion document covering the complete history for what happened next). | archive |

## The CodePlex team roster (primary source)

Two saved Wayback Machine captures of CodePlex's own team-membership pages, retrieved manually since this research pass's own tooling can't reach `web.archive.org` directly, give an actual before-and-after picture of who ran the project — as concrete as evidence gets short of the live site.

**4-Apr-2009** (`tvscout.codeplex.com/People/ProjectPeople.aspx` — the project's older `ASP.NET` WebForms-era people page, only capture found):

| Username | Role |
|---|---|
| `aeoth` | Coordinator |
| `billsecond`, `dlavey`, `fraveu`, `FreQi`, `jmanghera` | Developer |

**8-Nov-2017** (`tvscout.codeplex.com/team/view` — the newer page CodePlex moved to; one of 38 captures of this URL spanning 13-Nov-2009 to 8-Nov-2017, only this one examined so far). Project title/description by this point: **"MediaScout"**, *"Metadata Fetcher for TV Shows and Movies, to be used with XBMC/MediaBrowser. Its developed in Visual C# targeting .Net Framework 4.0."* — with an active "Join Us" call (*"Looking for a C# dev and WPF Experts..."*) still posted weeks before CodePlex's read-only shutdown. 23 people total; the Coordinators and Developers among them, sorted by join date:

| Since | Username | Role |
|---|---|---|
| 18-Sep-2008 | `FreQi` | Coordinator |
| 19-Jul-2010 | `krishmav` | Coordinator |
| 26-Sep-2013 | `airwalker08` | Developer |
| 30-Sep-2013 | `rhelliwell` | Developer |

Three things stand out from comparing the two:

- **`FreQi` is the only person confirmed present in both snapshots**, and moved from Developer (2009) to Coordinator (2017) — the strongest candidate for whoever carried the project across most of its CodePlex lifetime, even if not its original founder. `FreQi`'s CodePlex "member since" date (18-Sep-2008) is the earliest hard date found anywhere for the project, predating this 2009 snapshot by about six months.
- **`aeoth`, the original 2009 Coordinator, doesn't appear anywhere in the 2017 roster** — nor do any of the other four 2009-era Developers (`billsecond`, `dlavey`, `fraveu`, `jmanghera`). The entire founding team, other than `FreQi`, had turned over completely by 2017.

## Why the trail (mostly) goes cold — and how part of it was recovered

CodePlex (Microsoft's open-source project host, 2006–2021) is where TV Scout and MediaScout lived. It went read-only in November 2017 and was fully shut down in 2021; Microsoft's own archive mirror (`archive.codeplex.com`) now 301-redirects straight to `microsoft.com` with no project data at all, and direct lookups against `tvscout.codeplex.com` / `mediascout.codeplex.com` no longer resolve (`ENOTFOUND` — confirmed directly while researching this document). That took the live wiki, discussion threads, issue tracker, and release history with it — almost certainly why no attribution had survived in this codebase until now.

However, the **Wayback Machine did capture the site while it was live** — 38 captures of the `/team/view` page alone, spanning 13-Nov-2009 to 8-Nov-2017, plus at least one earlier capture of the project's original `/People/ProjectPeople.aspx` page from 4-Apr-2009 — and [the team roster above](#the-codeplex-team-roster-primary-source) came from manually retrieving two of those captures and saving them locally, since this research pass's own tooling could not reach `web.archive.org` directly. That's the one part of the trail that isn't cold: the same technique — pulling more captures of `tvscout.codeplex.com` (home page, source code tab, discussions, documentation, license, and the 37 other `/team/view` captures between 2009 and 2017 not yet examined) — would very likely surface more, including possibly the project's original description/history text, the discussions where "V3_R3 (Reloaded)" was actually named.

The Internet Archive separately holds a bulk backup of CodePlex source/downloads ("MS CodePlex Archive ZIPs" / codeplexarchive.org), organized as ~800 GB of multi-gigabyte tar/zip shards keyed by first letter of project name — not browsable per-project, and not practical to search exhaustively in this pass. The TVScout/MediaScout project exports would be in the `t`- and `m`-lettered shards of that archive, if a future pass wants to dig further.

## A namesake false lead, noted for anyone searching later

A completely unrelated academic HCI research project, also called "TV Scout" (Patrick Baudisch, TV recommendation research prototype), turns up in web searches for the name. It has no connection to this codebase — different author, different purpose, different era of "TV Scout" as a name — and is called out here explicitly so it doesn't get conflated with the CodePlex TV Scout/MediaScout lineage in future research.

## Open questions

- Whether `aeoth` (Coordinator as of the Apr-2009 snapshot) founded the project solo, or alongside others who had already left by the time that snapshot was taken — no capture earlier than April 2009 has been found yet, so the true founding lineup is still unconfirmed. It's also unknown when or why `aeoth` left and `FreQi` became Coordinator in their place.
- What "V3_R3 (Reloaded)" refers to specifically — the "Reloaded" label implies a fork or rewrite effort with its own identity, distinct from the mainline "V3_R4," that hasn't been traced to a specific contributor or CodePlex artifact yet.
- What happened between the last traceable CodePlex-era activity (2013 document; 2017 roster snapshot still showing active recruitment) and the codebase resurfacing on GitHub in August 2020 (see the companion document covering the complete history). `th3snark`'s CodePlex account had been *following* the project since Jun-2015, but that only proves awareness, not access to source — how/when the actual codebase handoff happened (direct contact with a coordinator, a public CodePlex export/clone before shutdown, etc.) isn't recorded anywhere found so far.
- Whether other Wayback Machine captures of `tvscout.codeplex.com` (the home/description page, source code tab, discussions, documentation, license page, and the 37 other `/team/view` captures between 2009 and 2017 not yet examined) would fill in any of the above — this pass only pulled two "People" page captures.

## Sources

**Archive (primary source):**
- [`tvscout.codeplex.com/People/ProjectPeople.aspx`, captured 4-Apr-2009 00:08:19 UTC](http://web.archive.org/web/20090404000819/http://tvscout.codeplex.com/People/ProjectPeople.aspx) — the project's earliest known team snapshot, on CodePlex's original WebForms-era UI; the only Wayback capture found of this URL.
- [`tvscout.codeplex.com/team/view`, captured 8-Nov-2017 20:59:34 UTC](http://web.archive.org/web/20171108205934/http://tvscout.codeplex.com/team/view) — the CodePlex "People" page on its later UI: full Coordinators/Developers/Editors/Followers roster with join dates, plus the project's own title/description metadata and its still-open "Join Us" call for contributors. 38 total captures of this URL exist (13-Nov-2009 to 8-Nov-2017) — only this one has been examined so far.

Both retrieved manually and saved locally, since this research pass's own tooling couldn't reach `web.archive.org` directly.

Repo-internal (this document's other primary evidence): `git log --all`, `archive/MediaScout - Differences.docx` (including its embedded screenshots — sourced before the file's 24-Aug-2026 removal from the tree; still recoverable via git history), `Solution Items/CommonInfo.cs`, `MediaScoutGUI/Dialogs/AboutDialog.xaml` (licence text), `MediaScoutGUI.csproj`/`MediaScout.sln` (VS2013-era ClickOnce/publisher metadata), direct DNS/HTTP checks against `tvscout.codeplex.com`, `mediascout.codeplex.com`, and `archive.codeplex.com`.

Web (secondary, AI-summarized search results — treat as leads, not verified primary sources):
- [MediaScout - Media Manager Metadata Fetcher for XBMC and MediaBrowser](https://forum.kodi.tv/showthread.php?tid=77541) — Kodi community forum thread
- [TVScout - project - developer Fusion](https://www.developerfusion.com/project/13920/tvscout/) — third-party project directory listing (page itself now 404s)
- [MediaScout Download - Metadata](https://mediascout.software.informer.com/) and [MediaScout 3.0 Download](https://mediascout.software.informer.com/3.0/) — third-party software mirror/directory
- [MediaBrowser (Wikipedia)](https://en.wikipedia.org/wiki/MediaBrowser) — background on the Media Browser → Emby → Jellyfin lineage MediaScout's file formats target
- [MediaScout Alternative (AVForums, Sept 2010)](https://www.avforums.com/threads/mediascout-alternative.1327408/) — earliest found public sighting of "MediaScout" by name
- [CodePlex (Wikipedia)](https://en.wikipedia.org/wiki/CodePlex) and [CodePlex has been archived (Microsoft)](https://learn.microsoft.com/en-us/archive/blogs/codeplex/codeplex-has-been-archived) — CodePlex shutdown timeline
- [CodePlex Archive](https://codeplexarchive.org/) and [MS CodePlex Archive ZIPs (Internet Archive)](https://archive.org/details/sylirana_ms_codeplex_zips) — bulk backup of CodePlex project data, not practically searchable per-project in this pass
