using Jellyfin.Plugin.RandomCard.Injection;
using Jellyfin.Plugin.RandomCard.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.RandomCard;

/// <summary>
/// Registers the plugin services.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IRandomSource, CryptoRandomSource>();
        serviceCollection.AddSingleton<IMediaCatalog, JellyfinMediaCatalog>();
        serviceCollection.AddSingleton<RandomMediaService>();
        serviceCollection.AddSingleton<LibraryAnalyzer>();
        serviceCollection.AddTransient<IStartupFilter, InjectionStartupFilter>();
        serviceCollection.AddHostedService<FileTransformationRegistrar>();
    }
}
