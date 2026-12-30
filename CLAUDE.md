# Working on this repository

Jellyfin plugin (C#, `Jellyfin.Plugin.KeepWatchHistory/`) that gives a replaced movie or episode the watch history and date added of the item it replaced. Targets **Jellyfin 12 / .NET 10 only**. See README.md for setup and behaviour.

## How it works

- `ReplacementWatcher` (hosted service) listens to the library's `ItemAdded`, `ItemUpdated` and `ItemRemoved`. An item is handled once it has been quiet for 15 seconds, so a running scan is done with it.
- `RemovedItems` remembers removed items (user data keys, date added) in `removed.json` in the plugin's data folder. An item is a replacement when it shares a key with one of them.
- Jellyfin 12 parks a removed item's `UserData` rows on item `00000000-0000-0000-0000-000000000001` and reattaches them itself, but only on removal or first refresh. It misses files that sat side by side during a scan, and files identified later. `UserDataManager` also caches blank data if someone views the item in between, so always save through `IUserDataManager` (that refreshes the cache), not the database.
- `WatchRecord.Merge` holds the most-watched rule.
- Same-name replacements keep their item, but Jellyfin sets `DateCreated` to the new file's creation time. The watcher keeps every item's date in memory and puts it back only when the new date equals the file's, so a date set by hand is left alone.

## Test builds before pull requests

Test builds go through the KyleRobi Beta catalog, not zip files:

1. Commit the change on the working branch and push it. **Don't open a PR yet.**
2. Push the same commit to the `beta` branch (main + the change). The `beta` job publishes a pre-release tagged `beta-<version>` and adds it to `manifest-beta.json` on main. Tell the maintainer the version number and what to test.
3. Open the PR only after the maintainer confirms the build works.

Test builds are numbered `<latest release>.<100 + commit count>` (`0.1.0.<n>` before the first release).

## Testing

- Docker: `jellyfin/jellyfin:latest` with the DLL in `/config/plugins/Keep Watch History_<v>/`, a movie library with `movie.nfo` files (ids without internet) and two users with different watch data.
- Swap cases to cover: old removed and new added in one scan; new added a scan later; both present for one scan; ids found only on a later scan; same filename; two swaps in a row; an episode. Query the items between scans, so Jellyfin caches blank data.

## Releases

- Releases happen after the PR is merged, from the latest `main`. Claude publishes them with the **Publish release** button, but only after asking the maintainer and getting a yes each time:
  `gh api -X POST repos/kylerobi/jellyfin-plugin-keep-watch-history/actions/workflows/build.yml/dispatches -f ref=main -f 'inputs[release_version]=X.Y.Z' -f 'inputs[changelog]=What changed, for people updating'`
  (or Actions → Build → Run workflow on `main`). The workflow creates the `vX.Y.Z` tag and release, then updates `manifest.json`.
- Don't delete or recreate a release after the workflow has run: the zip is attached to the original release, so a recreated one has no download and Jellyfin fails to install it.
- The release job refuses tags that aren't the latest commit on `main`, checks the uploaded zip, then commits the new version to `manifest.json` on `main`. Never edit `manifest.json` by hand except to remove a broken entry or reword a version's `changelog`.
- A release's version can't be reused. If a release goes wrong, release the next version.

## Changelogs

Jellyfin shows each version's `changelog` in its plugin catalog, so people can see why they should update. Write it for them: what changed or got fixed, in plain words, not how the code changed.
- **Release:** pass `inputs[changelog]` to the Publish release button. Left blank, `scripts/changelog.py` lists the commits since the last release that changed the plugin's source (docs, workflow and manifest commits are left out).
- **Beta:** the commits on `beta` that aren't on `main` yet are listed the same way.
- A commit whose subject doesn't suit users can carry its own text as one or more `Changelog: ...` lines in its message; `Changelog: none` leaves it out.

## Tabs and Menus notice

The settings page starts with a notice that asks for the Tabs and Menus plugin (`needsTabsAndMenus`). Every plugin of the catalog has the same block; its source is `docs/needs-tabs-and-menus.html` in jellyfin-plugin-tabs-and-menus. Change it there first, then copy it.
