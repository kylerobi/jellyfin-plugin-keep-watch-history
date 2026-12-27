using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.KeepWatchHistory.Services;

/// <summary>A movie or episode that was removed from the library.</summary>
public class RemovedItem
{
    public Guid Id { get; set; }

    /// <summary>Jellyfin's user data keys (provider ids, for episodes with season and episode number).</summary>
    public List<string> Keys { get; set; } = new();

    public string Type { get; set; } = string.Empty;

    /// <summary>When it was first added. Null for placeholders of missing episodes, which have no file.</summary>
    public DateTime? DateCreated { get; set; }

    public DateTime Removed { get; set; }

    /// <summary>Items that already got their date from this one, so a later change by hand is left alone.</summary>
    public HashSet<Guid> DateGivenTo { get; set; } = new();
}

/// <summary>Remembers removed items for a while, also across restarts.</summary>
public class RemovedItems
{
    private readonly object _lock = new();
    private readonly ILogger<RemovedItems> _logger;
    private List<RemovedItem>? _items;

    public RemovedItems(ILogger<RemovedItems> logger)
    {
        _logger = logger;
    }

    private static string FilePath => Path.Combine(Plugin.Instance!.DataFolderPath, "removed.json");

    private static DateTime Oldest => DateTime.UtcNow.AddDays(-Math.Clamp(Plugin.Instance!.Configuration.Days, 1, 365));

    public void Add(RemovedItem item)
    {
        lock (_lock)
        {
            var items = Load();
            items.RemoveAll(i => i.Removed < Oldest || i.Id == item.Id);
            items.Add(item);
        }
    }

    public List<RemovedItem> Find(string type, Guid id, ICollection<string> keys)
    {
        lock (_lock)
        {
            return Load().Where(i => i.Type == type && i.Id != id && i.Removed >= Oldest && i.Keys.Any(keys.Contains)).ToList();
        }
    }

    public void MarkDateGiven(IEnumerable<RemovedItem> from, Guid to)
    {
        lock (_lock)
        {
            foreach (var item in from)
            {
                item.DateGivenTo.Add(to);
            }
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(Load()));
                File.Move(temp, FilePath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Could not save the list of removed items");
            }
        }
    }

    private List<RemovedItem> Load()
    {
        if (_items is null)
        {
            try
            {
                _items = File.Exists(FilePath) ? JsonSerializer.Deserialize<List<RemovedItem>>(File.ReadAllText(FilePath)) : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogWarning(ex, "Could not read the list of removed items; starting a new one");
            }

            _items ??= new List<RemovedItem>();
        }

        return _items;
    }
}
