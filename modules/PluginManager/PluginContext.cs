namespace SystemGameManager.PluginManager;

public sealed class PluginContext
{
    public string PluginId { get; }

    public string DataDirectory { get; }

    public PluginContext(string pluginId, string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);

        PluginId = pluginId;
        DataDirectory = Path.GetFullPath(dataDirectory);
    }
}