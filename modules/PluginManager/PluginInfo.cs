namespace SystemGameManager.PluginManager;

public enum PluginRuntimeStatus
{
    Disabled,
    Running,
    Stopped,
    Failed
}

public sealed record PluginInfo(
    string Id,
    string Name,
    string Description,
    string Author,
    string Version,
    string ApiVersion,
    string MinCoreVersion,
    bool IsEnabled,
    PluginRuntimeStatus Status,
    string? Error);
