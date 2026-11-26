namespace SystemGameManager.Handler;

using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SystemGameManager.Games.Entity;
using SystemGameManager.Games.Service;
using SystemGameManager.AudioManager.Service;
using SystemGameManager.Plugin;
using SystemGameManager.PluginManager;
using SystemGameManager.User.Entity;
using SystemGameManager.User.Service;
public static class WebApiHandler
{
    private static PluginManager? pluginManager;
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
        Action<User>? onUserSettingsUpdated = null)
    {
        WebApiHandler.pluginManager = pluginManager;
        web.CoreWebView2.WebMessageReceived += async (_, e) =>
        {
            var request = JsonSerializer.Deserialize<ApiRequest>(e.WebMessageAsJson);

            if (request == null)
                return;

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
                await setMethod(request, onUserSettingsUpdated);
            }else
            {
                if(request.Action == "changeGameImage")
                {
                    await ChangeGameImage(request, web);
                }
                else if (request.Action == "removeGameImage")
                {
                    await RemoveGameImage(request, web);
                }
                else if (request.Action == "findGameImageOnPc")
                {
                    await FindGameImageOnPc(request, web);
                }else if(request.Action == "removeGameFromView")
                {
                    await RemoveGameFromView(request);
                }
                else if(request.Action == "selectDefaultWallpaper")
                {
                    await SelectDefaultWallpaper(web);
                }
                else if(request.Action == "selectLivelyExe")
                {
                    await SelectLivelyExe(web);
                }
                else
                {
                    MessageBox.Show($"Unknown action: {request.Action}");
                }
            }
        };
    }

    private static async Task setMethod(ApiRequest request, Action<User>? onUserSettingsUpdated)
    {
        switch (request.Action)
        {
            case "setGames":
                await SetGames(request);
                break;
            case "setLaunchers":
                await SetLaunchers(request);
                break;
            case "setScreenForGame":
                await SetScreenForGame(request);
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
            case "setUserWallpaperSettings":
                SetUserWallpaperSettings(request);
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
            case "getScreens":
                await GetScreens(web);
                break;
            case "getScreenForGame":
                await GetScreenForGame(request, web);
                break;
            case "getPluginUiComponents":
                await GetPluginUiComponents(web);
                break;
            case "getPluginPages":
                await GetPluginPages(web);
                break;
            case "getPluginPage":
                await GetPluginPage(request, web);
                break;
            case "getUserSettings":
                await GetUserSettings(web);
                break;
            case "getDetectedWallpaperInfo":
                await GetDetectedWallpaperInfo(web);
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
    private static async Task GetLaunchers(WebView2 web)
    {
        await Send(web, "getLaunchers", Launcher.GetLaunchers());
    }
    private static async Task GetAudioDevices(WebView2 web)
    {
        await Send(web, "getAudioDevices", SystemAudioService.GetAudioOutputDeviceNames());
    }
    private static async Task GetScreens(WebView2 web)
    {
        await Send(web, "getScreens", Screen.AllScreens);
    }
    private static async Task GetScreenForGame(ApiRequest request, WebView2 web)
    {
        Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}");
        await Send(web, "getScreenForGame", new { SerializedGameName = game.SerializedGameName, ScreenNumber = game.LivelyWallpaperScreen });   
    }
    
    private static async Task SetGames(ApiRequest request)
    {
        Game[] games = JsonSerializer.Deserialize<List<Game>>(request.Data?.ToString() ?? "[]").ToArray();
        Game.UpdateMultibleGames(games);
        // MessageBox.Show("Games were updated", "Information", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static async Task SetLaunchers(ApiRequest request)
    {
        
    }
    private static async Task SetScreenForGame(ApiRequest request)
    {
        Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}");
        Game.UpdateGame(game);
        _ = Task.Run(() => LivelyWallpaper.Instance.ApplyNow(game));
        msgbox("Screen for game set successfully.");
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
                Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}");
                game.GameImage = path;
                Game.UpdateGame(game);
                _ = Task.Run(() => LivelyWallpaper.Instance.ApplyNow(game));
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
            _ = Task.Run(() => LivelyWallpaper.Instance.ApplyNow(game));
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

    private static async Task RemoveGameFromView(ApiRequest request)
    {
        Game game = JsonSerializer.Deserialize<Game>(request.Data?.ToString() ?? "{}");
        game.IsRemovedFromView = true;
        Game.UpdateGame(game);
    }

    private static async Task GetUserSettings(WebView2 web)
    {
        await Send(web, "getUserSettings", User.GetUser());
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

    private static void SetUserWallpaperSettings(ApiRequest request)
    {
        var settings = JsonSerializer.Deserialize<UserWallpaperSettingsRequest>(request.Data?.ToString() ?? "{}");
        User.UpdateWallpaperSettings(settings?.DefaultWallpaperPath, settings?.LivelyExePath);
    }

    private static async Task SelectDefaultWallpaper(WebView2 web)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Bilder|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|Alle Dateien|*.*"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        var user = User.GetUser();
        User.UpdateWallpaperSettings(dialog.FileName, user.LivelyExePath);
        await GetUserSettings(web);
        await GetDetectedWallpaperInfo(web);
    }

    private static async Task SelectLivelyExe(WebView2 web)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "Lively CLI|livelycu.exe|Programme|*.exe"
        };

        if (dialog.ShowDialog() != DialogResult.OK)
            return;

        var user = User.GetUser();
        User.UpdateWallpaperSettings(user.DefaultWallpaperPath, dialog.FileName);
        await GetUserSettings(web);
        await GetDetectedWallpaperInfo(web);
    }

    private static async Task GetDetectedWallpaperInfo(WebView2 web)
    {
        var user = User.GetUser();
        await Send(web, "getDetectedWallpaperInfo", new
        {
            WindowsWallpaperPath = WindowsWallpaperService.StartupWallpaperPath,
            LivelyExePath = LivelyLocator.FindLivelyExe(user.LivelyExePath)
        });
    }

    private static async Task GetPluginUiComponents(WebView2 web)
    {
        var components = new List<object>();
        foreach (PluginInfo plugin in GetRunningUiPlugins())
        {
            try
            {
                string pluginDirectory = GetPluginUiDirectory(plugin.Id);
                string hostName = MapPluginVirtualHost(web, plugin.Id, pluginDirectory);
                string entryPage = plugin.Ui.EntryPage;
                string entryPath = Path.Combine(pluginDirectory, entryPage);
                IPluginMessageHandler? handler = pluginManager?.GetPlugin<IPluginMessageHandler>(plugin.Id);
                if (handler is not null)
                {
                    SubscribeToPluginMessages(web, plugin.Id, handler);
                }

                components.Add(new
                {
                    PluginId = plugin.Id,
                    plugin.Name,
                    BaseUri = GetPluginResourceBaseUri(hostName, entryPage["view/".Length..]),
                    Html = await File.ReadAllTextAsync(entryPath)
                });
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
                components.Add(new
                {
                    PluginId = plugin.Id,
                    plugin.Name,
                    Error = ex.Message
                });
            }
        }

        await Send(web, "getPluginUiComponents", components);
    }

    private static async Task GetPluginPages(WebView2 web)
    {
        var pluginsWithPages = new List<object>();
        foreach (PluginInfo plugin in GetRunningUiPlugins())
        {
            try
            {
                string pluginDirectory = GetPluginUiDirectory(plugin.Id);
                string hostName = MapPluginVirtualHost(web, plugin.Id, pluginDirectory);
                string viewDirectory = Path.Combine(pluginDirectory, "view");
                string pagesDirectory = Path.Combine(viewDirectory, "pages");
                if (!Directory.Exists(pagesDirectory))
                {
                    continue;
                }

                var pages = Directory.EnumerateFiles(pagesDirectory, "*.html", SearchOption.AllDirectories)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .Select(path => new
                    {
                        Path = Path.GetRelativePath(viewDirectory, path).Replace('\\', '/'),
                        Title = Path.GetFileNameWithoutExtension(path)
                    })
                    .ToArray();
                if (pages.Length == 0)
                {
                    continue;
                }

                pluginsWithPages.Add(new
                {
                    PluginId = plugin.Id,
                    plugin.Name,
                    HostName = hostName,
                    Pages = pages
                });
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            }
        }

        await Send(web, "getPluginPages", pluginsWithPages);
    }

    private static async Task GetPluginPage(ApiRequest request, WebView2 web)
    {
        PluginPageRequest? pageRequest;
        try
        {
            pageRequest = JsonSerializer.Deserialize<PluginPageRequest>(
                GetJson(request.Data),
                PluginMessageJsonOptions);
        }
        catch (JsonException ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            await Send(web, "pluginPageLoadFailed", new { Error = "The plugin page request is invalid." });
            return;
        }

        PluginInfo? plugin = GetRunningUiPlugins().FirstOrDefault(info =>
            string.Equals(info.Id, pageRequest?.PluginId, StringComparison.OrdinalIgnoreCase));
        if (plugin is null || string.IsNullOrWhiteSpace(pageRequest?.PagePath))
        {
            await Send(web, "pluginPageLoadFailed", new { Error = "The requested plugin page is unavailable." });
            return;
        }

        try
        {
            string pluginDirectory = GetPluginUiDirectory(plugin.Id);
            string viewDirectory = Path.GetFullPath(Path.Combine(pluginDirectory, "view"));
            string pagesDirectory = Path.GetFullPath(Path.Combine(viewDirectory, "pages"));
            string pagePath = Path.GetFullPath(Path.Combine(
                viewDirectory,
                pageRequest.PagePath.Replace('/', Path.DirectorySeparatorChar)));
            string relativePagePath = Path.GetRelativePath(pagesDirectory, pagePath);
            if (relativePagePath == ".."
                || relativePagePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || Path.IsPathRooted(relativePagePath)
                || !string.Equals(Path.GetExtension(pagePath), ".html", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(pagePath))
            {
                throw new InvalidDataException("The requested page must be an HTML file inside the plugin's view/pages folder.");
            }

            string hostName = MapPluginVirtualHost(web, plugin.Id, pluginDirectory);
            await Send(web, "getPluginPage", new
            {
                PluginId = plugin.Id,
                Title = Path.GetFileNameWithoutExtension(pagePath),
                BaseUri = GetPluginResourceBaseUri(hostName, pageRequest.PagePath),
                Html = await File.ReadAllTextAsync(pagePath)
            });
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            await Send(web, "pluginPageLoadFailed", new { Error = ex.Message });
        }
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

    private static PluginInfo[] GetRunningUiPlugins()
    {
        return pluginManager?.GetPlugins()
            .Where(plugin => plugin.IsEnabled
                && plugin.Status == PluginRuntimeStatus.Running
                && plugin.Ui.Enabled)
            .ToArray() ?? [];
    }

    private static string GetPluginUiDirectory(string pluginId)
    {
        return pluginManager?.GetPluginDirectory(pluginId)
            ?? throw new InvalidOperationException($"Plugin '{pluginId}' does not provide an enabled UI.");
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

    private static string GetPluginVirtualHostName(string pluginId)
    {
        string slug = string.Concat(pluginId.ToLowerInvariant()
            .Select(character => char.IsAsciiLetterOrDigit(character) ? character : '-'));
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pluginId)))[..12].ToLowerInvariant();
        return $"plugin-{slug}-{hash}";
    }

    private static string GetPluginResourceBaseUri(string hostName, string relativePath)
    {
        string? directory = Path.GetDirectoryName(relativePath);
        string path = string.IsNullOrWhiteSpace(directory)
            ? string.Empty
            : directory.Replace('\\', '/').Trim('/');
        return $"https://{hostName}/{path}/";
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

    private sealed class PluginPageRequest
    {
        public string PluginId { get; set; } = string.Empty;
        public string PagePath { get; set; } = string.Empty;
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

    private sealed class UserWallpaperSettingsRequest
    {
        public string? DefaultWallpaperPath { get; set; }
        public string? LivelyExePath { get; set; }
    }

    private sealed class UserBackgroundSettingsRequest
    {
        public bool EnableBackgroundRunning { get; set; }
        public bool CloseToBackground { get; set; }
        public bool StartWithWindows { get; set; }
        public bool StartInBackground { get; set; }
    }
}