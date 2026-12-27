using System.Collections.Concurrent;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations;
using Jellyfin.Database.Implementations.Entities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.KeepWatchHistory.Services;

/// <summary>
/// Notices when a removed movie or episode comes back as a new item (same provider ids) and gives the new item the old
/// one's watch history and date added.
/// Jellyfin parks the records of a removed item in the database and tries to reattach them itself, but only during the
/// scan that removes or first identifies the item. It misses items that existed next to each other for a while or were
/// identified later, and it doesn't refresh watch data it has already cached.
/// A file replaced under the same name keeps its item and history, but Jellyfin can set its date added to the new
/// file's date, so that is put back too.
/// </summary>
public sealed class ReplacementWatcher : BackgroundService
{
    // Where Jellyfin keeps the watch records of removed items.
    private static readonly Guid DetachedId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    // Items are looked at once nothing has happened to them for this long, so a running scan is done with them.
    private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(15);

    private readonly ConcurrentDictionary<Guid, DateTime> _waiting = new();
    private readonly ConcurrentQueue<(RemovedItem Record, BaseItem Item)> _justRemoved = new();

    // The date added of every movie and episode, to notice when Jellyfin changes one.
    private readonly ConcurrentDictionary<Guid, DateTime> _dates = new();
    private readonly ILibraryManager _library;
    private readonly IUserManager _users;
    private readonly IUserDataManager _userData;
    private readonly IDbContextFactory<JellyfinDbContext> _database;
    private readonly RemovedItems _removed;
    private readonly ILogger<ReplacementWatcher> _logger;

    public ReplacementWatcher(
        ILibraryManager library,
        IUserManager users,
        IUserDataManager userData,
        IDbContextFactory<JellyfinDbContext> database,
        RemovedItems removed,
        ILogger<ReplacementWatcher> logger)
    {
        _library = library;
        _users = users;
        _userData = userData;
        _database = database;
        _removed = removed;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _library.ItemAdded += OnItemChanged;
        _library.ItemUpdated += OnItemChanged;
        _library.ItemRemoved += OnItemRemoved;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
            RememberDates();
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken).ConfigureAwait(false);
                HandleRemoved();
                var due = _waiting.Where(w => w.Value < DateTime.UtcNow - Quiet).ToList();
                foreach (var item in due)
                {
                    if (_waiting.TryRemove(item))
                    {
                        await HandleAsync(item.Key, stoppingToken).ConfigureAwait(false);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Jellyfin is stopping.
        }
        finally
        {
            _library.ItemAdded -= OnItemChanged;
            _library.ItemUpdated -= OnItemChanged;
            _library.ItemRemoved -= OnItemRemoved;
        }
    }

    private static bool IsWatched(BaseItem? item) => item is Movie or Episode;

    // The item's own id is one of its keys too, but it never matches another item.
    private static List<string> KeysOf(BaseItem item)
        => item.GetUserDataKeys().Where(k => !string.IsNullOrEmpty(k) && !Guid.TryParse(k, out _)).Distinct().ToList();

    private void OnItemChanged(object? sender, ItemChangeEventArgs e)
    {
        if (IsWatched(e.Item))
        {
            _waiting[e.Item.Id] = DateTime.UtcNow;
        }
    }

    private void OnItemRemoved(object? sender, ItemChangeEventArgs e)
    {
        if (!IsWatched(e.Item))
        {
            return;
        }

        _waiting.TryRemove(e.Item.Id, out _);
        _dates.TryRemove(e.Item.Id, out _);
        var keys = KeysOf(e.Item);
        if (keys.Count > 0)
        {
            _justRemoved.Enqueue((new RemovedItem
            {
                Id = e.Item.Id,
                Keys = keys,
                Type = e.Item.GetType().Name,
                DateCreated = e.Item.IsVirtualItem ? null : e.Item.DateCreated,
                Removed = DateTime.UtcNow
            }, e.Item));
        }
    }

    /// <summary>Remembers what was removed and looks for replacements that are already in the library.</summary>
    private void HandleRemoved()
    {
        var removed = new List<(RemovedItem Record, BaseItem Item)>();
        while (_justRemoved.TryDequeue(out var entry))
        {
            _removed.Add(entry.Record);
            removed.Add(entry);
        }

        if (removed.Count == 0)
        {
            return;
        }

        _removed.Save();
        foreach (var (record, old) in removed)
        {
            try
            {
                foreach (var item in FindCopies(old))
                {
                    if (item.Id != old.Id && KeysOf(item).Any(record.Keys.Contains))
                    {
                        _waiting.TryAdd(item.Id, DateTime.UtcNow);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not look for a replacement of {Name}", old.Name);
            }
        }
    }

    private IReadOnlyList<BaseItem> FindCopies(BaseItem old)
    {
        if (old is Episode episode)
        {
            return episode.SeriesId == Guid.Empty || episode.IndexNumber is null || episode.ParentIndexNumber is null
                ? Array.Empty<BaseItem>()
                : _library.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = new[] { BaseItemKind.Episode },
                    AncestorIds = new[] { episode.SeriesId },
                    ParentIndexNumber = episode.ParentIndexNumber,
                    IndexNumber = episode.IndexNumber,
                    Recursive = true
                });
        }

        var ids = old.ProviderIds.Where(p => p.Key is nameof(MetadataProvider.Tmdb) or nameof(MetadataProvider.Imdb))
            .ToDictionary(p => p.Key, p => p.Value);
        return ids.Count == 0
            ? Array.Empty<BaseItem>()
            : _library.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { BaseItemKind.Movie },
                HasAnyProviderId = ids,
                Recursive = true
            });
    }

    private void RememberDates()
    {
        try
        {
            foreach (var item in _library.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = new[] { BaseItemKind.Movie, BaseItemKind.Episode },
                IsVirtualItem = false,
                Recursive = true
            }))
            {
                _dates.TryAdd(item.Id, item.DateCreated);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not read the current dates added");
        }
    }

    private async Task HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var item = _library.GetItemById(id);
            if (item is null || !IsWatched(item))
            {
                return;
            }

            var keys = KeysOf(item);
            var replaced = _removed.Find(item.GetType().Name, id, keys);
            var config = Plugin.Instance!.Configuration;
            if (config.KeepHistory && replaced.Count > 0)
            {
                await KeepHistoryAsync(item, keys, cancellationToken).ConfigureAwait(false);
            }

            if (config.KeepDateAdded && !item.IsVirtualItem)
            {
                await KeepDateAsync(item, replaced, cancellationToken).ConfigureAwait(false);
            }

            _dates[id] = item.DateCreated;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not carry watch history over to item {Id}", id);
        }
    }

    private async Task KeepHistoryAsync(BaseItem item, List<string> keys, CancellationToken cancellationToken)
    {
        List<UserData> rows;
        await using (var db = await _database.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            rows = await db.UserData.AsNoTracking()
                .Where(r => r.ItemId == item.Id || (r.ItemId == DetachedId && keys.Contains(r.CustomDataKey)))
                .ToListAsync(cancellationToken).ConfigureAwait(false);
        }

        if (rows.Count == 0)
        {
            return;
        }

        // Moves the parked records to this item, so they are used only once.
        if (rows.Any(r => r.ItemId == DetachedId))
        {
            await _library.ReattachUserDataAsync(item, cancellationToken).ConfigureAwait(false);
        }

        foreach (var records in rows.GroupBy(r => r.UserId))
        {
            var user = _users.GetUserById(records.Key);
            if (user is null)
            {
                continue;
            }

            var best = WatchRecord.Merge(records.ToList(), keys[0]);

            // What Jellyfin currently shows, which can be an outdated cached copy.
            var shown = _userData.GetUserDataBatch(new[] { item }, user).GetValueOrDefault(item.Id);
            if (shown is null || !WatchRecord.Same(shown, best) || records.Any(r => r.ItemId == DetachedId))
            {
                _userData.SaveUserData(user, item, best, UserDataSaveReason.Import, cancellationToken);
                _logger.LogInformation("Kept watch history of {Name} for user {User}: played {Played}, {Plays} plays", item.Name, user.Id, best.Played, best.PlayCount);
            }
        }
    }

    private async Task KeepDateAsync(BaseItem item, List<RemovedItem> replaced, CancellationToken cancellationToken)
    {
        var dates = new List<DateTime>();
        var from = replaced.Where(r => r.DateCreated.HasValue && !r.DateGivenTo.Contains(item.Id)).ToList();
        if (from.Count > 0)
        {
            _removed.MarkDateGiven(from, item.Id);
            _removed.Save();
            dates.AddRange(from.Select(r => r.DateCreated!.Value));
        }

        // Same item, new file: Jellyfin set the date to the file's own. A date changed by hand doesn't match the file.
        if (_dates.TryGetValue(item.Id, out var before) && before < item.DateCreated && IsFileDate(item))
        {
            dates.Add(before);
        }

        var date = dates.Where(d => d != default).DefaultIfEmpty(DateTime.MaxValue).Min();
        if (date >= item.DateCreated)
        {
            return;
        }

        _logger.LogInformation("Kept date added of {Name}: {Date:yyyy-MM-dd}", item.Name, date);
        item.DateCreated = date;
        await _library.UpdateItemAsync(item, item.GetParent(), ItemUpdateType.None, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsFileDate(BaseItem item)
        => item.IsFileProtocol && File.Exists(item.Path)
            && (File.GetCreationTimeUtc(item.Path) - item.DateCreated).Duration() < TimeSpan.FromSeconds(2);
}
