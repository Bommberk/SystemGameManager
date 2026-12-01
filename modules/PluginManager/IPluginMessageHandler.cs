namespace SystemGameManager.PluginManager;

using System.Text.Json;

public interface IPluginMessageHandler : IPlugin
{
    event Action<PluginUiMessage>? MessageToUi;

    Task<object?> HandleMessageAsync(
        string action,
        JsonElement data,
        CancellationToken cancellationToken);
}

public sealed record PluginUiMessage(string Action, object? Data);
