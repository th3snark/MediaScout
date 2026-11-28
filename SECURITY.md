# Security Policy

## Supported versions

Only the latest release of MediaScout receives security fixes. Please update to the latest version from the [download page](https://mediascout.e2e4.co.uk/download/) before reporting, in case the problem is already fixed.

## Reporting a vulnerability

Please report security problems privately, not in a public issue.

Use GitHub's private reporting: open this repository's **Security** tab and choose **Report a vulnerability**. Only you and the maintainer can see the report.

Please include:

- what you found and why it matters,
- the MediaScout version and Windows version,
- the steps or a sample file that reproduce it (never include real API keys or personal data; use fake ones),
- anything you already know about a fix.

MediaScout is maintained by one person in their spare time. I aim to acknowledge a report within a week and to tell you what I plan to do about it, but I cannot promise a fix date. I will credit you in the release notes if you would like that.

## What is in scope

- The MediaScout application: how it reads metadata files, handles names and paths, downloads images, subtitles and ffmpeg, opens links, and stores settings.
- The update feed and download site at `mediascout.e2e4.co.uk` and `downloads.mediascout.e2e4.co.uk`.
- The release workflow in this repository.

## What is out of scope

- Problems in TMDB, TheTVDB or OpenSubtitles themselves; please report those to the service.
- Problems that need an attacker who already controls the user's Windows account or can already run code as them.
- API keys are stored in plain text in the user's settings file. This is known and documented on the [privacy page](https://mediascout.e2e4.co.uk/privacy/).

## If you find a secret

If you find an API key, token or password in this repository or its history, please report it the same way. Do not use it.
