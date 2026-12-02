<#
.SYNOPSIS
Builds TestMachine as a download and puts it on GitHub as a release.

.DESCRIPTION
Claude written, Romaji

What it does, in order, stopping at the first thing that is wrong:
  1. Checks that the working tree is clean and that the current commit is on GitHub.
     The release is tagged on GitHub's copy of the commit, so a build of anything
     else would not be the code its tag points at.
  2. Checks that the version hasn't been released already.
  3. Runs every test project, one at a time ("dotnet test" doesn't work here).
  4. Publishes TestMachine for each runtime, self-contained, so the person who
     downloads it doesn't need .NET. The scenario and tuning folders go with it.
  5. Zips each one into publish/, which git ignores.
  6. Makes the GitHub release, which makes the tag, and attaches the zips.

It never commits and never pushes a branch. The only thing it changes on GitHub is
the new tag and its release.

Needs the GitHub CLI, signed in once with:  gh auth login

.PARAMETER Version
The version to release, as 1.2.3 or 1.2.3-beta. The tag is the same with a "v" in front.

.PARAMETER Runtimes
What to build for. win-x64 unless told otherwise. linux-x64 and osx-arm64 also build,
but a zip made on Windows doesn't keep the "executable" mark those systems want, so
whoever unpacks it has to run "chmod +x TestMachine" once.

.PARAMETER Notes
The text of the release. Left out, GitHub writes it from the commits since the last release.

.PARAMETER Draft
Makes the release as a draft, which only you can see until you publish it on GitHub.

.PARAMETER SkipTests
Doesn't run the tests. For a second try right after they passed.

.PARAMETER DryRun
Builds and zips, and stops there. Nothing goes to GitHub, and a tree that isn't clean
or isn't pushed is a warning and not a stop. For checking the download before releasing it.

.EXAMPLE
.\release\release.ps1 0.1.0

.EXAMPLE
.\release\release.ps1 0.2.0-beta -Draft -Notes "Trying the new rulesets."

.EXAMPLE
.\release\release.ps1 0.1.0 -DryRun -SkipTests
#>
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [string]$Version,
    [string[]]$Runtimes = @('win-x64'),
    [string]$Notes,
    [switch]$Draft,
    [switch]$SkipTests,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
# The script is in the release folder, and everything it does is from the repository's root, one folder up.
Set-Location (Split-Path $PSScriptRoot -Parent)

# A problem that stops a real release is only worth a warning on a dry run, which sends nothing anywhere.
function Stop-OrWarn([string]$message) {
    if ($DryRun) { Write-Warning $message } else { throw $message }
}

function Write-Step([string]$message) {
    Write-Host ""
    Write-Host "== $message" -ForegroundColor Cyan
}

# --- The version ---

$Version = $Version.TrimStart('v')
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$') {
    throw "The version has to look like 1.2.3 or 1.2.3-beta. Got: $Version"
}
$tag = "v$Version"
$name = 'EpsilonCombatEngine'

# --- The GitHub CLI ---

$gh = $null
if (-not $DryRun) {
    $found = Get-Command gh -ErrorAction SilentlyContinue
    if ($found) {
        $gh = $found.Source
    }
    elseif (Test-Path "$env:ProgramFiles\GitHub CLI\gh.exe") {
        # A terminal that was open before gh was installed doesn't have it on its PATH yet.
        $gh = "$env:ProgramFiles\GitHub CLI\gh.exe"
    }
    else {
        throw "The GitHub CLI isn't installed. Install it with: winget install GitHub.cli"
    }
    & $gh auth token | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "The GitHub CLI isn't signed in. Run this once, then try again: gh auth login"
    }
}

# --- The commit ---

Write-Step "Checking the commit"

$branch = git rev-parse --abbrev-ref HEAD
$commit = git rev-parse HEAD
Write-Host "Branch $branch, commit $($commit.Substring(0, 7))"

if (git status --porcelain) {
    Stop-OrWarn "The working tree has changes that aren't committed. Commit or stash them first, so the download is the code its tag points at."
}

git fetch origin --quiet --tags
if ($LASTEXITCODE -ne 0) { throw "Couldn't reach GitHub to check what is pushed." }

if (-not (git branch -r --contains $commit)) {
    Stop-OrWarn "This commit isn't on GitHub yet. Push $branch first: the release is tagged on GitHub's copy."
}

if (git ls-remote --tags origin "refs/tags/$tag") {
    Stop-OrWarn "$tag is already a tag on GitHub. Pick the next version."
}

# --- The tests ---

if ($SkipTests) {
    Write-Step "Skipping the tests"
}
else {
    foreach ($project in Get-ChildItem -Directory -Filter '*-Test') {
        Write-Step "Testing $($project.Name)"
        dotnet run --project $project.Name -c Release
        if ($LASTEXITCODE -ne 0) { throw "$($project.Name) failed. Nothing was released." }
    }
}

# --- The builds ---

$zips = @()
foreach ($runtime in $Runtimes) {
    Write-Step "Publishing for $runtime"

    $folder = Join-Path 'publish' "$name-$tag-$runtime"
    $zip = "$folder.zip"
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    if (Test-Path $zip) { Remove-Item $zip -Force }

    # DebugType=none leaves the .pdb files out: they are for debugging, not for playing.
    dotnet publish TestMachine -c Release -r $runtime --self-contained `
        -p:PublishSingleFile=true -p:DebugType=none -p:Version=$Version `
        -o $folder --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Publishing for $runtime failed. Nothing was released." }

    if (-not (Test-Path (Join-Path $folder 'scenario'))) {
        throw "The published folder has no scenario folder, so the program would have no menu. Nothing was released."
    }

    # The folder itself goes in the zip, so unpacking it makes one folder and doesn't spill files around.
    Compress-Archive -Path $folder -DestinationPath $zip
    $zips += $zip
    Write-Host ("{0}  ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
}

# --- The release ---

if ($DryRun) {
    Write-Step "Dry run: nothing was sent to GitHub"
    Write-Host "The zips are in publish\. Unpack one somewhere else and try it."
    return
}

Write-Step "Releasing $tag"

$releaseArgs = @('release', 'create', $tag) + $zips + @('--target', $commit, '--title', $tag)
if ($Notes) { $releaseArgs += @('--notes', $Notes) } else { $releaseArgs += '--generate-notes' }
if ($Draft) { $releaseArgs += '--draft' }
if ($Version.Contains('-')) { $releaseArgs += '--prerelease' }

& $gh @releaseArgs
if ($LASTEXITCODE -ne 0) { throw "GitHub refused the release. The zips are still in publish\." }
