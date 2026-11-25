namespace SystemGameManager.PluginManager;

public interface IPlugin
{
    Task StartAsync(PluginContext context, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}