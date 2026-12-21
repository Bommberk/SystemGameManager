namespace SystemGameManager.Handler;

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SystemGameManager.AudioManager.Entity;
using SystemGameManager.Games.Entity;
using SystemGameManager.Games.Controller;
using SystemGameManager.Games.Service;
using SystemGameManager.AudioManager.Service;
using SystemGameManager.PluginManager;
using SystemGameManager.User.Entity;
using SystemGameManager.User.Service;
public static class WebApiHandler
{
    private static PluginManager? pluginManager;
    private static readonly SemaphoreSlim gameOperationLock = new(1, 1);
    private static readonly object pluginUiSubscriptionLock = new();
    private static readonly Dictionary<string, PluginUiSubscription> pluginUiSubscriptions = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object pluginVirtualHostLock = new();
    private static readonly Dictionary<string, string> pluginVirtualHostMappings = new(StringComparer.OrdinalIgnoreCase);
    private static readonly JsonSerializerOptions PluginMessageJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static void Initialize(
        WebView2 web,
        PluginManager pluginManager,
        Action<User>? onUserSettingsUpdated = null,
        Action<DynamicAudioSettings>? onDynamicAudioSettingsUpdated = null)
    {
        WebApiHandler.pluginManager = pluginManager;
        web.CoreWebView2.WebMessageReceived += async (_, e) =>
        {
            var request = JsonSerializer.Deserialize<ApiRequest>(e.WebMessageAsJson);

            if (request == null)
                return;

            bool isGameOperation = request.Action is "scanGames" or "getGames" or "getLaunchers" or "setGames" or "changeGameImage"
                or "removeGameImage" or "findGameImageOnPc" or "removeGameFromView";
            if (isGameOperation)
                await gameOperationLock.WaitAsync();

            try
            {
                if(request.Action != null)
                if (string.Equals(request.Action, "frontendError", StringComparison.Ordinal))
                {
                    LogFrontendError(request);
                }
                else if (request.Action == "pluginMessage")
                {
                    await HandlePluginMessage(request, web);
                }
                else if (request.Action.StartsWith("get"))
                {
                    await getMethod(request, web);
                }
                else if (request.Action.StartsWith("set"))
                {
                    await setMethod(request, onUserSettingsUpdated, onDynamicAudioSettingsUpdated);
                }else
                {
                    if(request.Action == "changeGameImage")
                    {
                        await ChangeGameImage(request, web);
                    }
                    else if (request.Action == "scanGames")
                    {
                        await ScanGames(web);
                    }
                    else if (request.Action == "removeGameImage")
                    {
                        await RemoveGameImage(request, web);
                    }
                    else if (request.Action == "findGameImageOnPc")
                    {
                        await FindGameImageOnPc(request, web);
                    }
                    else if (request.Action == "openInstallFolder")
                    {
                        OpenInstallFolder(request);
                    }
                    else if(request.Action == "removeGameFromView")
                    {
                        await RemoveGameFromView(request);
                    }
                    else
                    {
                        MessageBox.Show($"Unknown action: {request.Action}");
                    }
                }
                else
                {
                    MessageBox.Show($"Unknown action: {request.Action}");
                }
            }
            finally
            {
                if (isGameOperation)
                    gameOperationLock.Release();
            }
        };
    }

    public static void PreparePluginUiHosts(WebView2 web, PluginManager pluginManager)
    {
        IReadOnlyList<(string Id, string Directory)> directories;
        try
        {
            directories = pluginManager.GetPluginUiDirectories();
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            return;
        }

        foreach ((string pluginId, string directory) in directories)
        {
            try
            {
                MapPluginVirtualHost(web, pluginId, directory);
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            }
        }
    }

    private static async Task setMethod(
        ApiRequest request,
        Action<User>? onUserSettingsUpdated,
        Action<DynamicAudioSettings>? onDynamicAudioSettingsUpdated)
    {
        switch (request.Action)
        {
            case "setGames":
                await SetGames(request);
                break;
            case "setLaunchers":
                await SetLaunchers(request);
                break;
            case "setUserName":
                await SetUserName(request);
                break;
            case "setUserTheme":
                await SetUserTheme(request);
                break;
            case "setUserBackgroundSettings":
                SetUserBackgroundSettings(request, onUserSettingsUpdated);
                break;
            case "setDynamicAudioSettings":
                SetDynamicAudioSettings(request, onDynamicAudioSettingsUpdated);
                break;
            default:
                MessageBox.Show($"Unknown set action: {request.Action}");
                break;
        }
    }
    private static async Task getMethod(ApiRequest request, WebView2 web)
    {
        switch (request.Action)
        {
            case "getGames":
                await GetGames(web);
                break;
            case "getLaunchers":
                await GetLaunchers(web);
                break;
            case "getAudioDevices":
                await GetAudioDevices(web);
                break;
            case "getPluginScripts":
                await GetPluginScripts(web);
                break;
            case "getUserSettings":
                await GetUserSettings(web);
                break;
            case "getDynamicAudioSettings":
                await GetDynamicAudioSettings(web);
                break;
            default:
                MessageBox.Show($"Unknown get action: {request.Action}");
                break;
        }
    }

    private static async Task GetGames(WebView2 web)
    {
        await Send(web, "getGames", Game.GetGames());
    }

    private static async Task ScanGames(WebView2 web)
    {
        bool success = false;
        try
        {
            await Task.Run(() => new GameInfoController());
            success = true;
        }
        catch (Exception ex)
        {
            ErrorHandler.Log(ex, ErrorSeverity.Error);
        }
        await Send(web, "scanGames", new { success });
    }
    private static async Task GetLaunchers(WebView2 web)
    {
        await Send(web, "getLaunchers", Launcher.GetLaunchers());
    }
    private static async Task GetAudioDevices(WebView2 web)
    {
        await Send(web, "getAudioDevices", SystemAudioService.GetAudioOutputDeviceNames());
    }
    private static async Task SetGames(ApiRequest request)
    {
        List<Game> deserializedGames = JsonSerializer.Deserialize<List<Game>>(request.Data?.ToString() ?? "[]")
            ?? throw new JsonException("The games payload must not be null.");
        Game[] games = deserializedGames.ToArray();
        Game.UpdateMultibleGames(games);
        // MessageBox.Show("Games were updated", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static async Task SetLaunchers(ApiRequest request)
    {
        
    }
    private static async Task ChangeGameImage(ApiRequest request, WebView2 web)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Bilder|*.png;*.jpg;*.jpeg;*.webp;*.gif|Alle Dateien|*.*"
        };

        try{
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                string path = dialog.FileName;
                if(request == null || request.Data == null)
                {
                    ErrorHandler.Handle(new Exception("No game data provided for changing image."), ErrorSeverity.Error);
                    return;
                }
                

                Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}")
                    ?? throw new JsonException("The game payload must not be null.");
                game.GameImage = path;
                Game.UpdateGame(game);
                await Send(web, "gameImageChanged", new { SerializedGameName = game.SerializedGameName, GameImage = game.GameImage });
            }
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Error);
        }
    }

    private static async Task RemoveGameImage(ApiRequest request, WebView2 web)
    {
        if (request.Data is null)
        {
            ErrorHandler.Handle(new InvalidOperationException("No game data provided for removing its image."), ErrorSeverity.Error);
            return;
        }

        Game? game = JsonSerializer.Deserialize<Game>(request.Data.ToString() ?? "{}");
        if (game is null)
        {
            ErrorHandler.Handle(new InvalidOperationException("Game data could not be read for removing its image."), ErrorSeverity.Error);
            return;
        }

        try
        {
            game.GameImage = await new SteamGridDBService().GetGameGridImageUrlAsync(game.Name);
        }
        catch (Exception exception) when (
            exception is HttpRequestException
                or TaskCanceledException
                or System.Text.Json.JsonException
                or UriFormatException
                or InvalidOperationException
                or IOException)
        {
            game.GameImage = null;
            ErrorHandler.Log(
                new HttpRequestException($"SteamGridDB fallback lookup failed for '{game.Name}' after removing its custom image.", exception),
                ErrorSeverity.Warning);
        }

        Game.UpdateGame(game);
        await Send(web, "gameImageChanged", new
        {
            SerializedGameName = game.SerializedGameName,
            GameImage = game.GameImage
        });
    }

    private static async Task FindGameImageOnPc(ApiRequest request, WebView2 web)
    {
        if (request.Data is null)
        {
            ErrorHandler.Handle(new InvalidOperationException("No game data provided for finding an image."), ErrorSeverity.Error);
            return;
        }

        Game? game = JsonSerializer.Deserialize<Game>(request.Data.ToString() ?? "{}");
        if (game is null)
        {
            ErrorHandler.Handle(new InvalidOperationException("Game data could not be read for finding an image."), ErrorSeverity.Error);
            return;
        }

        try
        {
            string? imagePath = GameService.FindGameImageInPictures(game.Name);
            if (imagePath is null)
            {
                await Send(web, "gameImageNotFound", new { GameName = game.Name });
                return;
            }

            game.GameImage = imagePath;
            Game.UpdateGame(game);
            await Send(web, "gameImageChanged", new
            {
                SerializedGameName = game.SerializedGameName,
                GameImage = game.GameImage
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Error);
        }
    }

    private static void OpenInstallFolder(ApiRequest request)
    {
        string? gameName = request.Data is JsonElement { ValueKind: JsonValueKind.String } data
            ? data.GetString()
            : null;
        Game? game = string.IsNullOrWhiteSpace(gameName)
            ? null
            : Game.GetGames().FirstOrDefault(game => game.SerializedGameName == gameName);

        if (game is null || string.IsNullOrWhiteSpace(game.InstallFolderPath)
            || !Path.IsPathFullyQualified(game.InstallFolderPath) || !Directory.Exists(game.InstallFolderPath))
        {
            MessageBox.Show("Der Installationsordner des Spiels wurde nicht gefunden.", "Ordner öffnen",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = game.InstallFolderPath,
                UseShellExecute = true
            });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Error);
        }
    }

    private static async Task RemoveGameFromView(ApiRequest request)
    {
        Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}")
            ?? throw new JsonException("The game payload must not be null.");
        game.IsRemovedFromView = true;
        Game.UpdateGame(game);
    }

    private static async Task GetUserSettings(WebView2 web)
    {
        await Send(web, "getUserSettings", User.GetUser());
    }

    private static async Task GetDynamicAudioSettings(WebView2 web)
    {
        await Send(web, "getDynamicAudioSettings", DynamicAudioSettings.GetSettings());
    }

    private static void SetDynamicAudioSettings(
        ApiRequest request,
        Action<DynamicAudioSettings>? onDynamicAudioSettingsUpdated)
    {
        try
        {
            var settingsRequest = JsonSerializer.Deserialize<DynamicAudioSettingsRequest>(
                request.Data?.ToString() ?? "{}");

            if (settingsRequest?.IsEnabled is null
                || settingsRequest.LoudGameMusicPercent is null
                || settingsRequest.QuietGameMusicPercent is null
                || settingsRequest.QuietGameLevelDbfs is null
                || settingsRequest.LoudGameLevelDbfs is null)
            {
                throw new InvalidDataException("Dynamic audio settings are incomplete.");
            }

            var settings = DynamicAudioSettings.UpdateSettings(
                settingsRequest.IsEnabled.Value,
                settingsRequest.LoudGameMusicPercent.Value,
                settingsRequest.QuietGameMusicPercent.Value,
                settingsRequest.QuietGameLevelDbfs.Value,
                settingsRequest.LoudGameLevelDbfs.Value);

            onDynamicAudioSettingsUpdated?.Invoke(settings);
        }
        catch (JsonException exception)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
        }
        catch (InvalidDataException exception)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
        }
    }

    private static async Task SetUserName(ApiRequest request)
    {
        var settings = JsonSerializer.Deserialize<UserSettingsRequest>(request.Data?.ToString() ?? "{}");
        User.UpdateName(settings?.Name);
    }

    private static async Task SetUserTheme(ApiRequest request)
    {
        var settings = JsonSerializer.Deserialize<UserSettingsRequest>(request.Data?.ToString() ?? "{}");
        User.UpdateTheme(settings?.Theme);
    }

    private static void SetUserBackgroundSettings(ApiRequest request, Action<User>? onUserSettingsUpdated)
    {
        var settings = JsonSerializer.Deserialize<UserBackgroundSettingsRequest>(request.Data?.ToString() ?? "{}");
        var user = User.UpdateBackgroundSettings(
            settings?.EnableBackgroundRunning ?? false,
            settings?.CloseToBackground ?? false,
            settings?.StartWithWindows ?? false,
            settings?.StartInBackground ?? false);

        try
        {
            UserStartupService.Update(user);
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning);
        }

        onUserSettingsUpdated?.Invoke(user);
    }

    private static async Task GetPluginScripts(WebView2 web)
    {
        var scripts = new List<object>();
        foreach (PluginInfo plugin in GetRunningPlugins())
        {
            try
            {
                string pluginDirectory = pluginManager?.GetPluginDirectory(plugin.Id)
                    ?? throw new InvalidOperationException($"Plugin '{plugin.Id}' directory is unavailable.");
                string entryPath = Path.Combine(pluginDirectory, "view", "assets", "script", PluginManager.UiEntryScript);
                if (!File.Exists(entryPath))
                {
                    continue;
                }

                string hostName = GetPreparedPluginVirtualHost(plugin.Id, pluginDirectory);
                IPluginMessageHandler? handler = pluginManager?.GetPlugin<IPluginMessageHandler>(plugin.Id);
                if (handler is not null)
                {
                    SubscribeToPluginMessages(web, plugin.Id, handler);
                }
                scripts.Add(new
                {
                    PluginId = plugin.Id,
                    plugin.Name,
                    Url = $"https://{hostName}/assets/script/{PluginManager.UiEntryScript}"
                });
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
                scripts.Add(new
                {
                    PluginId = plugin.Id,
                    plugin.Name,
                    Error = ex.Message
                });
            }
        }

        await Send(web, "getPluginScripts", scripts);
    }

    private static async Task HandlePluginMessage(ApiRequest request, WebView2 web)
    {
        PluginMessageRequest? message;
        try
        {
            message = JsonSerializer.Deserialize<PluginMessageRequest>(
                GetJson(request.Data),
                PluginMessageJsonOptions);
        }
        catch (JsonException ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            return;
        }

        if (message is null
            || string.IsNullOrWhiteSpace(message.PluginId)
            || string.IsNullOrWhiteSpace(message.RequestId)
            || string.IsNullOrWhiteSpace(message.Action))
        {
            return;
        }

        IPluginMessageHandler? handler = pluginManager?.GetPlugin<IPluginMessageHandler>(message.PluginId);
        if (handler is null)
        {
            await Send(web, "pluginMessageResponse", new
            {
                message.PluginId,
                message.RequestId,
                Success = false,
                Error = "The requested plugin is not running."
            });
            return;
        }

        SubscribeToPluginMessages(web, message.PluginId, handler);
        try
        {
            object? result = await handler.HandleMessageAsync(
                message.Action,
                message.Data,
                CancellationToken.None);
            await Send(web, "pluginMessageResponse", new
            {
                message.PluginId,
                message.RequestId,
                Success = true,
                Data = result,
                Error = (string?)null
            });
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            await Send(web, "pluginMessageResponse", new
            {
                message.PluginId,
                message.RequestId,
                Success = false,
                Error = ex.Message
            });
        }
    }

    private static PluginInfo[] GetRunningPlugins()
    {
        return pluginManager?.GetPlugins()
            .Where(plugin => plugin.IsEnabled
                && plugin.Status == PluginRuntimeStatus.Running)
            .ToArray() ?? [];
    }

    private static string MapPluginVirtualHost(WebView2 web, string pluginId, string pluginDirectory)
    {
        string hostName = GetPluginVirtualHostName(pluginId);
        string viewDirectory = Path.GetFullPath(Path.Combine(pluginDirectory, "view"));
        lock (pluginVirtualHostLock)
        {
            if (pluginVirtualHostMappings.TryGetValue(hostName, out string? existingDirectory))
            {
                if (!string.Equals(existingDirectory, viewDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Plugin UI host '{hostName}' is already mapped to another directory.");
                }
                return hostName;
            }

            web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                hostName,
                viewDirectory,
                CoreWebView2HostResourceAccessKind.Allow);
            pluginVirtualHostMappings.Add(hostName, viewDirectory);
        }
        return hostName;
    }

    private static string GetPreparedPluginVirtualHost(string pluginId, string pluginDirectory)
    {
        string hostName = GetPluginVirtualHostName(pluginId);
        string viewDirectory = Path.GetFullPath(Path.Combine(pluginDirectory, "view"));
        lock (pluginVirtualHostLock)
        {
            if (!pluginVirtualHostMappings.TryGetValue(hostName, out string? mappedDirectory)
                || !string.Equals(mappedDirectory, viewDirectory, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Plugin UI host for '{pluginId}' was not prepared before navigation. Restart the application after installing the plugin.");
            }
        }
        return hostName;
    }

    private static string GetPluginVirtualHostName(string pluginId)
    {
        string slug = string.Concat(pluginId.ToLowerInvariant()
            .Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-'));
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pluginId)))[..12].ToLowerInvariant();
        return $"plugin-{slug}-{hash}";
    }

    private static void SubscribeToPluginMessages(WebView2 web, string pluginId, IPluginMessageHandler plugin)
    {
        lock (pluginUiSubscriptionLock)
        {
            if (pluginUiSubscriptions.TryGetValue(pluginId, out PluginUiSubscription? subscription))
            {
                if (subscription.Plugin.TryGetTarget(out IPluginMessageHandler? existing)
                    && ReferenceEquals(existing, plugin))
                {
                    return;
                }

                if (subscription.Plugin.TryGetTarget(out existing))
                {
                    existing.MessageToUi -= subscription.Handler;
                }
            }

            Action<PluginUiMessage> handler = message => QueuePluginUiMessage(web, pluginId, message);
            plugin.MessageToUi += handler;
            pluginUiSubscriptions[pluginId] = new PluginUiSubscription(
                new WeakReference<IPluginMessageHandler>(plugin),
                handler);
        }
    }

    private static void QueuePluginUiMessage(WebView2 web, string pluginId, PluginUiMessage message)
    {
        try
        {
            if (web.IsDisposed)
            {
                return;
            }

            if (web.InvokeRequired)
            {
                web.BeginInvoke(new Action(() => _ = SendPluginUiMessage(web, pluginId, message)));
            }
            else
            {
                _ = SendPluginUiMessage(web, pluginId, message);
            }
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
    }

    private static async Task SendPluginUiMessage(WebView2 web, string pluginId, PluginUiMessage message)
    {
        try
        {
            await Send(web, "pluginUiMessage", new
            {
                PluginId = pluginId,
                message.Action,
                message.Data
            });
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
    }

    private static string GetJson(object? value)
    {
        return value is JsonElement jsonElement
            ? jsonElement.GetRawText()
            : value?.ToString() ?? "{}";
    }

    private static void LogFrontendError(ApiRequest request)
    {
        try
        {
            FrontendErrorRequest? error = JsonSerializer.Deserialize<FrontendErrorRequest>(
                GetJson(request.Data),
                PluginMessageJsonOptions);
            if (error is null || string.IsNullOrWhiteSpace(error.Message))
            {
                return;
            }

            ErrorHandler.Log(
                new InvalidOperationException(
                    $"WebView JavaScript error at {error.Source}:{error.LineNumber}: {error.Message}"),
                ErrorSeverity.Error);
        }
        catch (JsonException exception)
        {
            ErrorHandler.Log(exception, ErrorSeverity.Warning);
        }
    }

    private static async Task Send(WebView2 web, string action, object data)
    {
        var json = JsonSerializer.Serialize(new
        {
            action,
            data,
        });

        await web.ExecuteScriptAsync($"""
            window.apiResponse({json});
        """);
    }

    private class ApiRequest
    {
        [JsonPropertyName("action")]
        public string? Action { get; set; }
        [JsonPropertyName("data")]
        public object? Data { get; set; }
    }

    private sealed class PluginMessageRequest
    {
        public string PluginId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public JsonElement Data { get; set; }
    }

    private sealed class FrontendErrorRequest
    {
        public string Message { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public int LineNumber { get; set; }
    }

    private sealed record PluginUiSubscription(
        WeakReference<IPluginMessageHandler> Plugin,
        Action<PluginUiMessage> Handler);

    private sealed class UserSettingsRequest
    {
        public string? Name { get; set; }
        public string? Theme { get; set; }
    }

    private sealed class UserBackgroundSettingsRequest
    {
        public bool EnableBackgroundRunning { get; set; }
        public bool CloseToBackground { get; set; }
        public bool StartWithWindows { get; set; }
        public bool StartInBackground { get; set; }
    }

    private sealed class DynamicAudioSettingsRequest
    {
        public bool? IsEnabled { get; set; }
        public int? LoudGameMusicPercent { get; set; }
        public int? QuietGameMusicPercent { get; set; }
        public int? QuietGameLevelDbfs { get; set; }
        public int? LoudGameLevelDbfs { get; set; }
    }
}