# ScryLens

The search and recommendation engine of [ScryLens](https://github.com/ale-grassi/scrylens) by Alessandro Grassi ("Herz"),
MIT License (`LICENSE.txt`), with its data. Everything is embedded in the app, which never contacts the ScryLens site.

| File | What it is |
|---|---|
| `scrylens.wasm` | The engine, run by Wasmtime. It imports nothing: it can only compute on the data it is given. |
| `cards.bin.gz` | The card pack (`SLPK` v1): texts, Scryfall tags, prices, EDHREC ranks. |
| `model.bin.gz` | The Commander Synergy-192 model. |
| `combos.bin.gz` | The combos of Commander Spellbook. |
| `manifest.json` | The site's manifest of these files: date, original names, SHA-256. |

The files belong together (they number the cards in the same way), so they are only updated together: `just
update-scrylens` downloads and checks them, then run the unit tests (`ScryLensAssetsTests`, `ScryLensEngineTests`). Cards
printed after the manifest's date are unknown to ScryLens until the next update.
