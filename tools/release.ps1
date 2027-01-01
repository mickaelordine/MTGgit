# Releases the app: updates the ScryLens data shipped inside it, runs the unit tests, commits the new data, then pushes main
# with the version tag. The tag starts .github/workflows/release.yml, which builds the GitHub release the app updates from.
# Nothing is pushed unless every step before succeeded.
param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$data = 'src/CommanderDeckBuilder.Data/ScryLens'
$notes = 'src/CommanderDeckBuilder.Data/ReleaseNotes/release-notes.json'

function Invoke-Git {
    $output = & git @args
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed." }
    $output
}

function Invoke-Release {
    if ($Tag -notmatch '^v?(\d+\.\d+\.\d+)$') { throw "'$Tag' is not a version: use for example 0.2.0 or v0.2.0." }
    $version = $Matches[1]
    $name = "v$version"

    # 1. Only what is committed on an up-to-date main can be released.
    if ((Invoke-Git branch --show-current) -ne 'main') { throw 'Releases are made from main: switch to it first.' }
    $changes = Invoke-Git status --porcelain
    if ($changes) { throw "Commit (or put away) these changes first, they would not be in the release:`n$($changes -join "`n")" }
    Invoke-Git fetch --quiet --tags origin
    & git merge-base --is-ancestor origin/main HEAD
    if ($LASTEXITCODE -ne 0) { throw 'main is behind origin/main: pull first.' }
    $last = Invoke-Git tag --list 'v*' | Where-Object { $_ -match '^v\d+\.\d+\.\d+$' } | ForEach-Object { [version]$_.Substring(1) } | Sort-Object | Select-Object -Last 1
    if ($last -and [version]$version -le $last) { throw "$name must be newer than the last release, v$last." }
    if ((Get-Content $notes -Raw -Encoding UTF8 | ConvertFrom-Json).releases.version -notcontains $version) {
        Write-Warning "release-notes.json has nothing for ${version}: the app will show no What's new banner."
    }

    # 2. The data of today, kept only if the tests pass with it.
    $committed = $false
    try {
        & "$PSScriptRoot\scrylens\update.ps1"
        & dotnet test tests\CommanderDeckBuilder.Tests\CommanderDeckBuilder.Tests.csproj --artifacts-path bin\tmp
        if ($LASTEXITCODE -ne 0) { throw 'The unit tests failed: nothing was released.' }
        Invoke-Git add -- $data
        if (Invoke-Git diff --cached --name-only) { Invoke-Git commit --quiet -m "Update the ScryLens data for $name" }
        $committed = $true
    }
    finally {
        # The folder had no changes before: this only takes the new data away.
        if (-not $committed) { & git restore --staged --worktree -- $data }
    }

    # 3. main and the tag go together, or not at all.
    Invoke-Git tag $name
    try { Invoke-Git push --atomic origin main $name }
    catch {
        & git tag --delete $name
        throw "The push failed: nothing was released. Run the command again. $_"
    }

    Write-Host "$name is pushed. GitHub is now building the release: https://github.com/mickaelordine/MTGgit/actions" -ForegroundColor Green
}

try { Invoke-Release }
catch {
    Write-Host "Release stopped: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
