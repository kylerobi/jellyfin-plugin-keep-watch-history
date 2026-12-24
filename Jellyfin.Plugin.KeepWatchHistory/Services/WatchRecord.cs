using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.KeepWatchHistory.Services;

public static class WatchRecord
{
    /// <summary>
    /// Combines one user's records for the same movie or episode so the most-watched state is kept: played if any is
    /// played, the highest play count, and the rest from the record that was used last.
    /// </summary>
    public static UserItemData Merge(IReadOnlyCollection<UserData> records, string key)
    {
        var latest = records.OrderByDescending(r => r.LastPlayedDate).ThenByDescending(r => r.PlayCount).ThenByDescending(r => r.PlaybackPositionTicks).First();
        var played = records.Any(r => r.Played);
        return new UserItemData
        {
            Key = key,
            Played = played,
            PlayCount = records.Max(r => r.PlayCount),
            LastPlayedDate = latest.LastPlayedDate,

            // An older resume position only matters while the item hasn't been finished.
            PlaybackPositionTicks = latest.PlaybackPositionTicks > 0 || played
                ? latest.PlaybackPositionTicks
                : records.Max(r => r.PlaybackPositionTicks),
            IsFavorite = records.Any(r => r.IsFavorite),
            Likes = latest.Likes ?? records.FirstOrDefault(r => r.Likes.HasValue)?.Likes,
            Rating = latest.Rating ?? records.FirstOrDefault(r => r.Rating.HasValue)?.Rating,
            AudioStreamIndex = latest.AudioStreamIndex,
            SubtitleStreamIndex = latest.SubtitleStreamIndex
        };
    }

    public static bool Same(UserItemData a, UserItemData b)
        => a.Played == b.Played && a.PlayCount == b.PlayCount && a.PlaybackPositionTicks == b.PlaybackPositionTicks
            && a.IsFavorite == b.IsFavorite && a.LastPlayedDate == b.LastPlayedDate && a.Likes == b.Likes && a.Rating == b.Rating;
}
