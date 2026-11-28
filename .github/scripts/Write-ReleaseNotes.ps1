# Writes the GitHub Release text for one version: that version's section of RELEASE_NOTES.md,
# then links to the downloads on R2 (the only place the files are kept; the release attaches none).
# Run locally to check the output: ./.github/scripts/Write-ReleaseNotes.ps1 -Version 3.2.7 -OutFile notes.md
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$OutFile,
    [string]$NotesPath = "RELEASE_NOTES.md",
    [string]$DownloadsBaseUrl = "https://downloads.mediascout.e2e4.co.uk"
)

$ErrorActionPreference = "Stop"

# Headings look like "## 3.2.7.0 — 28-Nov-2026"; a tag gives "3.2.7", so a trailing ".0" is optional.
$escaped = [regex]::Escape($Version.TrimStart("v"))
$heading = "^## $escaped(\.0)?\s"

$section = [System.Collections.Generic.List[string]]::new()
$inSection = $false
foreach ($line in Get-Content $NotesPath -Encoding utf8) {
    if ($line -match "^## ") {
        if ($inSection) { break }
        $inSection = $line -match $heading
        continue
    }
    if ($inSection) { $section.Add($line) }
}

if (-not $inSection) {
    throw "No section for version $Version in $NotesPath."
}

$body = ($section -join "`n").Trim()
if (-not $body) { $body = "No user-visible changes are listed for this version." }

$text = @"
$body

## Download

* [MediaScout-win-Setup.exe]($DownloadsBaseUrl/MediaScout-win-Setup.exe) (installer)
* [MediaScout-win-Portable.zip]($DownloadsBaseUrl/MediaScout-win-Portable.zip) (portable, no installer)
* [checksums.sha256]($DownloadsBaseUrl/checksums.sha256) (SHA-256 of both files)

These links always give the latest release. Installed copies of MediaScout update themselves. More on the [download page](https://mediascout.e2e4.co.uk/download/).
"@

Set-Content -Path $OutFile -Value $text -Encoding utf8
