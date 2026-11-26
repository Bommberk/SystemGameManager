namespace HotKeysPlugin;

using System.Text.Json;
using SystemGameManager.AudioManager.Service;
using SystemGameManager.PluginManager;

public sealed class HotKeysPlugin : IPluginMessageHandler
{
    public event Action<PluginUiMessage>? MessageToUi;

    public async Task StartAsync(PluginContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HotKeyListener.KeysCaptured += OnKeysCaptured;
        try
        {
            await HotKeyListener.StartAsync(cancellationToken);
        }
        catch
        {
            HotKeyListener.KeysCaptured -= OnKeysCaptured;
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await HotKeyListener.StopAsync();
        }
        finally
        {
            HotKeyListener.KeysCaptured -= OnKeysCaptured;
            MessageToUi = null;
        }
    }

    public Task<object?> HandleMessageAsync(
        string action,
        JsonElement data,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return action switch
        {
            "getHotKeys" => Result(GetHotKeys()),
            "getAudioDevices" => Result(SystemAudioService.GetAudioOutputDeviceNames()),
            "startHotKeyCapture" => StartCapture(),
            "cancelHotKeyCapture" => CancelCapture(),
            "saveHotKey" => SaveHotKey(data),
            "deleteHotKey" => DeleteHotKey(data),
            _ => throw new NotSupportedException($"HotKeys does not support UI action '{action}'.")
        };
    }

    private static object GetHotKeys()
    {
        return HotKey.GetHotKeys().Select(hotKey => new
        {
            hotKey.Name,
            hotKey.Description,
            hotKey.MusicVolumePercent,
            hotKey.GameVolumePercent,
            hotKey.AudioOutputDevice,
            hotKey.KeyCodes,
            hotKey.GameSerializedName,
            KeyDisplay = HotKeyListener.GetKeyDisplayName(hotKey.KeyCodes)
        }).ToArray();
    }

    private static async Task<object?> StartCapture()
    {
        await HotKeyListener.StartCaptureAsync();
        return true;
    }

    private static async Task<object?> CancelCapture()
    {
        await HotKeyListener.CancelCaptureAsync();
        return true;
    }

    private Task<object?> SaveHotKey(JsonElement data)
    {
        var hotKey = JsonSerializer.Deserialize<HotKey>(data.GetRawText())
            ?? throw new InvalidDataException("The hotkey payload is empty or invalid.");
        if (string.IsNullOrWhiteSpace(hotKey.Name) || string.IsNullOrWhiteSpace(hotKey.KeyCodes))
        {
            throw new InvalidDataException("A hotkey requires a name and a key combination.");
        }

        HotKey.Save(new HotKey(
            hotKey.Name,
            hotKey.KeyCodes,
            hotKey.Description,
            hotKey.MusicVolumePercent,
            hotKey.GameVolumePercent,
            hotKey.AudioOutputDevice,
            hotKey.GameSerializedName));
        return Result(GetHotKeys());
    }

    private Task<object?> DeleteHotKey(JsonElement data)
    {
        var request = JsonSerializer.Deserialize<DeleteHotKeyRequest>(data.GetRawText())
            ?? throw new InvalidDataException("The hotkey deletion payload is empty or invalid.");
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new InvalidDataException("A hotkey name is required.");
        }

        HotKey.Delete(request.Name);
        return Result(GetHotKeys());
    }

    private void OnKeysCaptured(string keyCodes)
    {
        MessageToUi?.Invoke(new PluginUiMessage("hotKeyCaptured", new
        {
            KeyCodes = keyCodes,
            KeyDisplay = HotKeyListener.GetKeyDisplayName(keyCodes)
        }));
    }

    private static Task<object?> Result(object? value) => Task.FromResult(value);

    private sealed class DeleteHotKeyRequest
    {
        public string Name { get; set; } = string.Empty;
    }
}
