# Updates the ScryLens engine and data shipped inside the app (src/CommanderDeckBuilder.Data/ScryLens) with what its site
# publishes today. Run by the maintainer before a release: the app itself never contacts the site.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$site = 'https://scrylens.agras.si'
$target = Join-Path $PSScriptRoot '..\..\src\CommanderDeckBuilder.Data\ScryLens'
$download = Join-Path ([IO.Path]::GetTempPath()) ('scrylens-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $download | Out-Null
try {
    Invoke-WebRequest "$site/manifest.json" -OutFile "$download\manifest.json" -UseBasicParsing
    $manifest = Get-Content "$download\manifest.json" -Raw | ConvertFrom-Json
    if ($manifest.format -ne 'SLPK' -or $manifest.version -ne 1) { throw 'ScryLens publishes its data in a format the app does not know.' }
    # The cards, the model and the combos number the cards in the same way: they are always updated together.
    $keys = $manifest.card_keys_sha12
    if ($manifest.models.synergy.card_keys_sha12 -ne $keys -or $manifest.combos.card_keys_sha12 -ne $keys) { throw 'The published files do not belong together.' }
    $files = @(
        @{ Name = 'scrylens.wasm'; Source = $manifest.wasm_file; Hash = ($manifest.wasm_file -replace '^scrylens-|\.wasm$') },
        @{ Name = 'cards.bin.gz'; Source = $manifest.pack_file; Hash = $manifest.pack_sha256_12 },
        @{ Name = 'model.bin.gz'; Source = $manifest.models.synergy.file; Hash = $manifest.models.synergy.sha256_12 },
        @{ Name = 'combos.bin.gz'; Source = $manifest.combos.file; Hash = $manifest.combos.sha256_12 }
    )
    foreach ($file in $files) {
        if (-not $file.Hash) { throw "No hash for $($file.Name)." }
        Invoke-WebRequest "$site/$($file.Source)" -OutFile "$download\$($file.Name)" -UseBasicParsing
        if (-not (Get-FileHash "$download\$($file.Name)" -Algorithm SHA256).Hash.ToLowerInvariant().StartsWith($file.Hash)) { throw "$($file.Source) is damaged." }
    }
    # Everything was checked: only now the shipped files are replaced.
    Copy-Item "$download\*" $target -Force
    Write-Host "ScryLens data of $($manifest.built_at): $($manifest.n_cards) cards, $($manifest.combos.n_variants) combos. Now run: just test unit"
}
finally {
    Remove-Item $download -Recurse -Force
}
