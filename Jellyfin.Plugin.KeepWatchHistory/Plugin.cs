using Jellyfin.Plugin.KeepWatchHistory.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.KeepWatchHistory;

/// <summary>
/// Carries watch history and the date added over when a movie or episode file is replaced under a new name.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public static Plugin? Instance { get; private set; }

    public override string Name => "Keep Watch History";

    public override string Description => "Keeps watch history and date added when movie and episode files are replaced.";

    public override Guid Id => Guid.Parse("c94bb6fa-b7c6-4334-a75d-cf0234deffa7");

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = Name,
                EmbeddedResourcePath = $"{GetType().Namespace}.Web.configPage.html"
            }
        };
    }
}
