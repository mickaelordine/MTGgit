# Release notes

`release-notes.json` feeds the **What's new** banner shown after an update. It is compiled into the app (embedded
resource of `CommanderDeckBuilder.Data`), like the Hidden Gems list.

```json
{
  "releases": [
    { "version": "0.1.4", "changes": ["One line per change, as users should read it."] },
    { "version": "0.1.3", "changes": ["..."] }
  ]
}
```

- Add an entry for the version **before tagging the release** (`v0.1.4` → `"version": "0.1.4"`), newest first.
- After an update the banner lists every release newer than the last one the user dismissed, up to the running
  version. A user with no record yet (first start with the banner, or a new install) sees the newest entry up to the
  running version. Development runs (not installed) show nothing.
- The last seen version is kept in `%LocalAppData%/CommanderDeckBuilder/whats-new-seen.txt`.

The unit tests (`ReleaseNotesSourceTests`) check that the shipped file is valid.
