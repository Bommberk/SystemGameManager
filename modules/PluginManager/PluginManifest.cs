namespace SystemGameManager.PluginManager;

public sealed class PluginManifest
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string Author { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public string ApiVersion { get; init; } = string.Empty;

    public string MinCoreVersion { get; init; } = string.Empty;

    public string EntryAssembly { get; init; } = string.Empty;

    public string EntryType { get; init; } = string.Empty;

    public PluginUiManifest Ui { get; init; } = new();
}

public sealed class PluginUiManifest
{
    public bool Enabled { get; init; }

    public string EntryPage { get; init; } = string.Empty;

    public string Icon { get; init; } = string.Empty;
}