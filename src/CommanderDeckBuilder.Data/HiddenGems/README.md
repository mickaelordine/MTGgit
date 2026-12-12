# Hidden Gems

`hidden-gems.json` is the list shown on the app's **Hidden Gems** page. It is compiled into the app (embedded resource
of `CommanderDeckBuilder.Data`), so every release — a new install or an update — carries the list as it is in the
repository when the release is built. Users cannot edit it.

```json
{
  "categories": ["Win condition", "Card draw", "Targeted removal", "Drain"],
  "gems": [
    { "card": "Exact card name", "category": "Card draw", "why": "Why it is interesting (optional)." }
  ]
}
```

- `categories`: the display order. A gem whose category is not listed opens a new category after these.
  Category names match case-insensitively.
- `card`: the exact English card name, as in Scryfall (one face of a double-faced card is enough): the picture comes
  from the local card catalog.
- `why`: a short note; may be omitted.

The unit tests (`HiddenGemSourceTests`) check that the shipped file is valid.
