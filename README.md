# Keep Watch History

A Jellyfin plugin that keeps watch history and the date added when a movie or episode file is replaced.

When a file is replaced under a new name, for example by Radarr or Sonarr with a different quality in the filename, Jellyfin removes the old item and adds a new one. The new one can show up as unwatched, and it appears under Recently Added again. This plugin makes the new item take over from the old one:

- **Watch history, for every user:** played mark, play count, resume position, favourite and rating. If there are several records for the same title, the most-watched one is kept: played beats unplayed, and the highest play count wins.
- **Date added:** the replacement keeps the date of the file it replaced. This also covers files replaced under the same name, where Jellyfin can set the date to the new file's.

Jellyfin 12 already carries over most watch history by itself. The plugin covers the cases it misses, such as when the old and new files are both in the folder during a scan, or when the new file is identified later.

## Screenshots

![The Keep Watch History settings page](docs/screenshots/settings.png)

## Requirements

- Jellyfin 12 or newer.
- Titles need a TMDb or IMDb id (movies), or a series id plus season and episode numbers (episodes), which Jellyfin normally finds by itself.
- No other plugins are needed.

## Install

1. In Jellyfin, open **Dashboard → Plugins → Repositories** and add:
   - Name: `KyleRobi`
   - URL: `https://raw.githubusercontent.com/kylerobi/jellyfin-plugin-repo/main/manifest.json`
2. Open the plugin **Catalog**, install **Keep Watch History** and restart Jellyfin.

There is nothing to set up. It works for files replaced after the plugin was installed. Test builds of later versions appear in the `KyleRobi Beta` repository (same address, with `manifest-beta.json` at the end).

**Tabs and Menus:** Keep Watch History is meant to run together with [Tabs and Menus](https://github.com/kylerobi/jellyfin-plugin-tabs-and-menus). If that plugin is missing, the settings page offers to install it; if you still have Custom Tabs, it offers to replace it and keeps your tabs and settings. Keep Watch History works without it too.

## Works with

- **Radarr and Sonarr:** the plugin does not talk to them. It only reacts to Jellyfin removing one item and adding another, so any tool that replaces files (Radarr and Sonarr upgrades, manual swaps) is covered.
- **Optional plugins:** none. It does not depend on other plugins and does not touch their settings.

Tested on Jellyfin 12.4 in Docker with two users: the old and new file swapped in one scan, a gap between scans, both files present for one scan, ids found only on a later scan, same file name, two swaps in a row, and an episode. It has also been used on a real server for a movie replaced with a different quality. It has not been tested with Plex-style sync tools or on Jellyfin 10.x (not supported).

## Security and privacy

- The plugin has no web address of its own, makes no network requests and sends nothing anywhere.
- It changes watch data (played, play count, resume position, favourite, rating) and the date added on library items, for every user. Turn off "Keep watch history" or "Keep date added" on the settings page if you don't want that.
- It remembers items that were removed for the number of days you set, in `removed.json` in the plugin's data folder. The file holds Jellyfin item ids, provider ids and dates, not file paths, names or user names.
- Only administrators can open the settings page.

## Settings

Dashboard → Plugins → Keep Watch History:

| Setting | Default | What it does |
| --- | --- | --- |
| Keep watch history | On | Carries each user's watch history over. |
| Keep date added | On | Keeps replaced files out of Recently Added. |
| Days to wait for a replacement | 30 | A title that comes back within this many days counts as a replacement. |

Each change is written to the Jellyfin log, with lines that start with "Kept watch history of" or "Kept date added of".

## Build

`./build.sh` builds `dist/Jellyfin.Plugin.KeepWatchHistory.dll` with Docker.
