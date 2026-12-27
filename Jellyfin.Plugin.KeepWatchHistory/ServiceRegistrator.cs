using Jellyfin.Plugin.KeepWatchHistory.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.KeepWatchHistory;

public class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<RemovedItems>();
        serviceCollection.AddHostedService<ReplacementWatcher>();
    }
}
