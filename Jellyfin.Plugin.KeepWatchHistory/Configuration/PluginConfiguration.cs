using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.KeepWatchHistory.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Carry each user's watch history over to the replacement.</summary>
    public bool KeepHistory { get; set; } = true;

    /// <summary>Give the replacement the date added of the file it replaced.</summary>
    public bool KeepDateAdded { get; set; } = true;

    /// <summary>How many days after a file is removed a new one still counts as its replacement.</summary>
    public int Days { get; set; } = 30;
}
