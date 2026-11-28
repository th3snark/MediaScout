<#
.SYNOPSIS
  Runs the FlaUI UI tests for one or more functional areas (or all of them).
.EXAMPLE
  ./run-ui.ps1 OverrideDialog          # one area
  ./run-ui.ps1 OverrideDialog,Movies   # several
  ./run-ui.ps1 -Changed                # areas implied by `git diff` against HEAD (unknown paths -> everything)
  ./run-ui.ps1 -All                    # full suite
  ./run-ui.ps1 -Since v3.2.5           # areas touched by the commits since a tag (or the last full run)
  ./run-ui.ps1 -Changed -List          # only print the areas it would run
Areas: every [Trait("Area", "...")] in this project (the folders group them: Process, CancelAndErrors, Overrides, Dialogs, Settings, Browsing).
Drives the real desktop: needs an unlocked session and no running MediaScout.
#>
param(
    [string[]] $Area,
    [switch] $All,
    [switch] $Changed,
    [switch] $List,
    [string] $Since
)

# The areas are whatever the tests declare with [Trait("Area", "...")], so a new area needs no change here.
$known = @(Get-ChildItem -Path $PSScriptRoot -Recurse -Filter *.cs |
    Select-String -Pattern 'Trait\("Area", "(\w+)"' -AllMatches |
    ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$overrides = 'OverrideDialog', 'OverrideBadges', 'OverrideClear'
$root = Resolve-Path (Join-Path $PSScriptRoot '..')

if ($Since) { $Changed = $true }
if ($Changed) {
    $paths = if ($Since) {
        @(git -C $root diff --name-only $Since HEAD)   # committed since that ref (a tag, or the last full run)
    } else {
        @(git -C $root diff --name-only HEAD) + @(git -C $root ls-files --others --exclude-standard)
    }
    $paths = $paths | Where-Object { $_ }
    if (-not $paths) { Write-Host 'No changes; nothing to run.'; return }
    $Area = @()
    # Each changed path collects the areas of every pattern it matches. Only a path that no pattern covers falls back:
    # anything else in the app (or in the shared test infrastructure) runs everything, to be safe. (A plain `switch`
    # would not do: it runs every matching branch, so a final catch-all always fired.)
    $settingsAreas = 'Settings', 'Overwrite', 'Dialogs', 'Presets', 'FolderMonitoring', 'Startup'
    $movieRuns = 'MovieProcess', 'FetchStrip', 'Cancel', 'Errors', 'MoveUnsorted', 'PanelProcess', 'Reload', 'Movies', 'SessionBadges'
    $tvRuns = 'ProcessAll', 'FetchStrip', 'Cancel', 'Errors', 'MoveUnsorted', 'PanelProcess', 'Reload', 'SessionBadges'
    $map = [ordered]@{
        'MediaScout/Scouts/*'                         = 'ProcessAll', 'MovieProcess', 'FetchStrip', 'Cancel', 'Errors', 'MoveUnsorted', 'PanelProcess'
        'MediaScout/ViewModels/Settings/*'            = $settingsAreas
        'MediaScout/ViewModels/Dialogs/*'             = 'Dialogs', 'ImageDialogs', 'Subtitles', 'OverrideDialog'
        'MediaScout/ViewModels/MovieListViewModel.cs' = $movieRuns + $overrides
        'MediaScout/ViewModels/TVShowListViewModel.cs' = $tvRuns + $overrides
        'MediaScout/ViewModels/OperationBarViewModel.cs' = 'ProcessAll', 'MovieProcess', 'Cancel', 'Errors'
        'MediaScout/ViewModels/StatusBarViewModel.cs' = 'ProcessAll', 'Cancel'
        'MediaScout/ViewModels/StripPrompts.cs'       = 'FetchStrip'
        'MediaScout/ViewModels/TranscriptViewModel.cs' = 'Menus', 'ProcessAll', 'Errors'
        'MediaScout/ViewModels/HelpMenuViewModel.cs'  = 'Menus', 'Dialogs'
        'MediaScout/ViewModels/LibraryKeys.cs'        = $movieRuns + $tvRuns
        'MediaScout/Dialogs/Settings*'                = $settingsAreas
        'MediaScout/SettingsPanels/*'                 = $settingsAreas
        'MediaScout/Services/SettingsInteraction.cs'  = $settingsAreas
        'MediaScout/Dialogs/SubtitleManagement*'      = 'Subtitles'
        'MediaScout/Dialogs/Change*'                  = 'ImageDialogs'
        'MediaScout/Services/ImagePickerService.cs'   = 'ImageDialogs'
        'MediaScout/Dialogs/AppMessageBox*'           = 'MessageBox', 'Dialogs'
        'MediaScout/Helpers/AppMessageBox*'           = 'MessageBox', 'Dialogs'
        'MediaScout/Helpers/PresetHelper.cs'          = 'Presets'
        'MediaScout/Models/Preset*'                   = 'Presets'
        'MediaScout/Dialogs/*Override*'               = 'OverrideDialog'
        'MediaScout/Models/TitleOverrides*'           = $overrides + 'Movies'
        'MediaScout/Helpers/TitleOverrides*'          = $overrides + 'Movies'
        'MediaScout/GUITypes/*'                       = $overrides + 'Movies', 'Errors', 'Accessibility'
        'MediaScout/Wizard/*'                         = 'Startup'
        'MediaScout/MediaScoutApp.cs'                 = 'Startup', 'Launch'
        'MediaScout/MainWindow*'                      = $overrides + 'Startup', 'Menus', 'Search', 'Launch', 'Dialogs', 'Reload', 'DetailsView', 'PanelProcess', 'FolderMonitoring', 'Subtitles'
        'MediaScout/Helpers/FileSystemHelper.cs'      = 'Overwrite', 'MoveUnsorted', 'ProcessAll', 'MovieProcess'
        'MediaScout/Dialogs/*'                        = 'Dialogs'
        'MediaScout/Properties/Settings*'             = $settingsAreas
        'MediaScout/App.config'                       = $settingsAreas
    }
    $ignored = 'MediaScout.Tests/*', '*.md', 'website/*', 'ROADMAP*', 'Deployments/*', '.github/*'
    $everything = 'MediaScout.TestServices/*', 'MediaScout/Helpers/UiTestHooks.cs', 'MediaScout/Helpers/UserDataLocations.cs', 'MediaScout/*', 'MediaScout.UiTests/*'
    foreach ($p in $paths) {
        if ($ignored | Where-Object { $p -like $_ }) { continue }

        # A changed test class runs just the areas it declares; the fixture, base classes and this script run everything.
        if ($p -like 'MediaScout.UiTests/*.cs' -and $p -notlike 'MediaScout.UiTests/Infrastructure/*') {
            $file = Join-Path $root $p
            $own = if (Test-Path $file) {
                @(Select-String -Path $file -Pattern 'Trait\("Area", "(\w+)"' -AllMatches | ForEach-Object { $_.Matches } | ForEach-Object { $_.Groups[1].Value })
            } else { @() }
            if ($own) { $Area += $own; continue }
        }

        $hit = $false
        foreach ($pattern in $map.Keys) {
            if ($p -like $pattern) { $Area += $map[$pattern]; $hit = $true }
        }
        if (-not $hit -and ($everything | Where-Object { $p -like $_ })) {
            Write-Host "  $p is not mapped to an area: running everything"
            $Area = $known
            break
        }
    }
    $Area = $Area | Select-Object -Unique
    if (-not $Area) { Write-Host 'No UI-relevant changes; nothing to run.'; return }
}
elseif ($All -or -not $Area) {
    $Area = @()
}

if ($List) {
    Write-Host ("Would run: " + $(if ($Area.Count -and $Area.Count -lt $known.Count) { $Area -join ', ' } else { 'all areas' }))
    return
}

$env:MEDIASCOUT_UI_TESTS = '1'
$testArgs = @('test', '--project', (Join-Path $root 'MediaScout.UiTests'))
foreach ($a in $Area) {
    if ($a -notin $known) { throw "Unknown area '$a'. Known: $($known -join ', ')" }
    $testArgs += @('--filter-trait', "Area=$a")
}
if ($Area.Count -eq $known.Count) { $testArgs = $testArgs[0..2] }   # every area == full suite
Write-Host ("Running: " + $(if ($Area.Count) { $Area -join ', ' } else { 'all areas' }))

# Every run keeps its whole output, so the first failure of a long run can always be read afterwards.
$runs = Join-Path ([IO.Path]::GetTempPath()) 'mediascout-ui-runs'
New-Item -ItemType Directory -Force $runs | Out-Null
$log = Join-Path $runs ("run-{0:yyyyMMdd-HHmmss}.log" -f (Get-Date))
$recoveries = Join-Path ([IO.Path]::GetTempPath()) 'mediascout-ui-screenshots\recoveries.log'
$recoveriesBefore = if (Test-Path $recoveries) { @(Get-Content $recoveries).Count } else { 0 }

dotnet @testArgs 2>&1 | Tee-Object -FilePath $log
$exitCode = $LASTEXITCODE

$failed = @(Select-String -Path $log -Pattern '^failed ' | ForEach-Object { $_.Line })
if ($failed) {
    Write-Host ''
    Write-Host "$($failed.Count) failed, in the order they ran (first 10):"
    $failed | Select-Object -First 10 | ForEach-Object { Write-Host "  $_" }
}
if (Test-Path $recoveries) {
    $new = @(Get-Content $recoveries | Select-Object -Skip $recoveriesBefore)
    if ($new) {
        Write-Host ''
        Write-Host "The shared app was restarted $($new.Count) time(s) during the run:"
        $new | ForEach-Object { Write-Host "  $_" }
    }
}
Write-Host ''
Write-Host "Full log: $log"
exit $exitCode


