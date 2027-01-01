set shell := ["powershell.exe", "-c"]

build:
    dotnet build CommanderDeckBuilder.sln

test target="all":
    if ("{{target}}" -eq "unit") { just test-unit } elseif ("{{target}}" -eq "integration") { just test-integration } elseif ("{{target}}" -eq "all") { just test-unit; if ($?) { just test-integration } } else { throw "Unknown test target '{{target}}'. Use unit, integration, or omit the target." }

test-unit:
    dotnet test tests\CommanderDeckBuilder.Tests\CommanderDeckBuilder.Tests.csproj --no-restore

test-integration:
    dotnet test tests\CommanderDeckBuilder.Tests\CommanderDeckBuilder.Tests.csproj --no-restore -p:RunScryfallIntegrationTests=true --filter Category=Integration

coverage:
    if (Test-Path TestResults) { Remove-Item -Recurse -Force TestResults }
    dotnet test tests\CommanderDeckBuilder.Tests\CommanderDeckBuilder.Tests.csproj --no-restore --collect:"XPlat Code Coverage" --results-directory TestResults
    reportgenerator -reports:"TestResults\**\coverage.cobertura.xml" -targetdir:"TestResults\CoverageReport" -reporttypes:"Html;TextSummary" -assemblyfilters:"-CommanderDeckBuilder.Tests" -verbosity:Warning
    Get-Content TestResults\CoverageReport\Summary.txt
    Write-Host "HTML report: TestResults\CoverageReport\index.html"

all:
    just build
    just test all
    just coverage

run:
    dotnet run --project src\CommanderDeckBuilder.UI\CommanderDeckBuilder.UI.csproj

# Replaces the ScryLens engine and data shipped inside the app with today's (run it before a release, then the tests).
update-scrylens:
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\scrylens\update.ps1

# Releases a version, e.g. `just release 0.2.0`: updates ScryLens, runs the unit tests, commits the new data and pushes main
# with the tag v0.2.0, which makes GitHub build and publish the release.
release tag:
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\release.ps1 "{{tag}}"

# Publishes a self-contained win-x64 build and packs it with Velopack into Releases\ (Setup.exe, portable zip, update
# packages). Local only: the GitHub release is made by .github/workflows/release.yml when a vX.Y.Z tag is pushed.
pack version="0.1.0":
    dotnet publish src\CommanderDeckBuilder.UI\CommanderDeckBuilder.UI.csproj -c Release -r win-x64 --self-contained -p:Version={{version}} -o publish
    dotnet tool restore
    dotnet vpk pack --packId MTGgit --packVersion {{version}} --runtime win-x64 --packDir publish --mainExe CommanderDeckBuilder.UI.exe --packTitle MTGgit --icon src\CommanderDeckBuilder.UI\Assets\app.ico --outputDir Releases
