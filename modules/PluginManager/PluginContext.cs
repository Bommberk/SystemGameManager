namespace SystemGameManager.PluginManager;

using SystemGameManager.Events;
using SystemGameManager.Games.Service;

public sealed class PluginContext
{
    public string PluginId { get; }

    public string DataDirectory { get; }

    public IEventBus EventBus { get; }

    public IActiveGameStateSource ActiveGameState { get; }

    public PluginContext(
        string pluginId,
        string dataDirectory,
        IEventBus eventBus,
        IActiveGameStateSource activeGameState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentNullException.ThrowIfNull(eventBus);
        ArgumentNullException.ThrowIfNull(activeGameState);

        PluginId = pluginId;
        DataDirectory = Path.GetFullPath(dataDirectory);
        EventBus = eventBus;
        ActiveGameState = activeGameState;
    }
}