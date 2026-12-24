# Keep Watch History

A Jellyfin plugin that keeps watch history and the date added when a movie or episode file is replaced.

When a file is replaced under a new name, for example by Radarr or Sonarr with a different quality in the filename, Jellyfin removes the old item and adds a new one. The new one can show up as unwatched, and it appears under Recently Added again. This plugin makes the new item take over from the old one:

- **Watch history, for every user:** played mark, play count, resume position, favourite and rating. If there are several records for the same title, the most-watched one is kept: played beats unplayed, and the highest play count wins.
- **Date added:** the replacement keeps the date of the file it replaced. This also covers files replaced under the same name, where Jellyfin can set the date to the new file's.

Jellyfin 12 already carries over most watch history by itself. The plugin covers the cases it misses, such as when the old and new files are both in the folder during a scan, or when the new file is identified later.

## Requirements

Jellyfin 12 or newer. Titles need a TMDb or IMDb id (movies), or a series id plus season and episode numbers (episodes), which Jellyfin normally finds by itself.

## Install

The plugin is in beta for now, so it's only in the KyleRobi Beta repository.

1. In Jellyfin, open **Dashboard → Plugins → Repositories** and add:
   - Name: `KyleRobi Beta`
   - URL: `https://raw.githubusercontent.com/kylerobi/jellyfin-plugin-repo/main/manifest-beta.json`
2. Install **Keep Watch History** from the catalog and restart Jellyfin.

There is nothing to set up. It works for files replaced after the plugin was installed.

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
