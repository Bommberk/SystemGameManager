using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SystemGameManager.Events;
using SystemGameManager.Games.Entity;
using SystemGameManager.Handler;
using SystemGameManager.Games.Controller;
using SystemGameManager.Games.Service;
using SystemGameManager.PluginManager;
using SystemGameManager.User.Service;
using PluginManagerService = SystemGameManager.PluginManager.PluginManager;
using UserEntity = SystemGameManager.User.Entity.User;

namespace SystemGameManager.View2;

public partial class MainForm : Form
{
    private readonly EventBus eventBus = new();
    private readonly ActiveGameStateService activeGameState;
    private readonly PluginManagerService pluginManager;
    private readonly GameAudioController gameAudioController;
    private readonly TaskCompletionSource<bool> initializationCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Icon applicationIcon;
    private NotifyIcon? notifyIcon;
    private bool isExiting;
    private bool pluginShutdownInProgress;
    private bool pluginShutdownComplete;
    private readonly bool startInBackground;
    private readonly System.Windows.Forms.Timer windowSettingsTimer = new() { Interval = 500 };

    public Task Initialization => initializationCompletion.Task;

    public MainForm(bool startInBackground = false, UserEntity? userSettings = null)
    {
        activeGameState = new ActiveGameStateService(eventBus);
        pluginManager = new PluginManagerService(
            GlobalConfig.Settings.AppConfig.Version,
            eventBus,
            activeGameState);
        gameAudioController = new GameAudioController(activeGameState);
        userSettings ??= UserEntity.GetUser();
        UserStartupService.Update(userSettings);
        this.startInBackground = startInBackground && userSettings.EnableBackgroundRunning;
        applicationIcon = new Icon(Path.Combine(
            AppContext.BaseDirectory,
            "assets",
            "icons",
            "sysgamemanager_logo.ico"));
        Icon = applicationIcon;
        UpdateTrayIcon(userSettings.EnableBackgroundRunning);

        var web = new WebView2
        {
            Dock = DockStyle.Fill
        };

        Text = "System Game Manager v" + GlobalConfig.Settings.AppConfig.Version;
        if(!string.IsNullOrWhiteSpace(GlobalConfig.Settings.AppConfig.BetaVersion))
            Text += " beta." + GlobalConfig.Settings.AppConfig.BetaVersion;
        if(!GlobalConfig.Settings.AppConfig.State.Equals("stable", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(GlobalConfig.Settings.AppConfig.State))
            Text += " - " + GlobalConfig.Settings.AppConfig.State;
        RestoreWindowSettings(userSettings);

        Controls.Add(web);

        Move += (_, _) => ScheduleWindowSettingsSave();
        Resize += (_, _) => ScheduleWindowSettingsSave();
        windowSettingsTimer.Tick += (_, _) =>
        {
            windowSettingsTimer.Stop();
            SaveWindowSettings();
        };

        Load += async (_, _) =>
        {
            try
            {
                await web.EnsureCoreWebView2Async();

                WebApiHandler.Initialize(
                    web,
                    pluginManager,
                    updatedUser => UpdateTrayIcon(updatedUser.EnableBackgroundRunning),
                    gameAudioController.UpdateDynamicAudioSettings);

                var viewRoot = Path.Combine(AppContext.BaseDirectory, "view");

                if(GlobalConfig.Settings.AppConfig.Environment == "dev")
                {
                    viewRoot = Path.GetFullPath(Path.Combine(
                        AppContext.BaseDirectory,
                        "..","..", "..","view"
                    ));
                }

                web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "systemgamemanager",
                    viewRoot,
                    CoreWebView2HostResourceAccessKind.Allow);

                WebApiHandler.PreparePluginUiHosts(web, pluginManager);
                ConfigureLocalImageRequests(web.CoreWebView2);
                await ConfigureWebViewDiagnostics(web.CoreWebView2);
                var pluginStartupQueued = false;
                web.CoreWebView2.NavigationCompleted += (_, _) =>
                {
                    if (pluginStartupQueued)
                    {
                        return;
                    }

                    pluginStartupQueued = true;
                    BeginInvoke(new Action(() => _ = StartPluginsAsync(web)));
                };
                web.Source = new Uri("https://systemgamemanager/index.html");
                initializationCompletion.TrySetResult(true);
            }
            catch (Exception ex)
            {
                initializationCompletion.TrySetException(ex);
                ErrorHandler.Handle(ex, ErrorSeverity.Fatal);
            }
        };

        Shown += (_, _) =>
        {
            if (this.startInBackground)
            {
                Hide();
            }
        };

        FormClosing += async (_, e) =>
        {
            var settings = UserEntity.GetUser();
            SaveWindowSettings(settings);
            if (!isExiting && settings.EnableBackgroundRunning && settings.CloseToBackground)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            if (pluginShutdownComplete)
            {
                return;
            }

            e.Cancel = true;
            if (pluginShutdownInProgress)
            {
                return;
            }

            pluginShutdownInProgress = true;
            try
            {
                await pluginManager.DisposeAsync();
                pluginShutdownComplete = true;
                Close();
            }
            catch (Exception ex)
            {
                pluginShutdownInProgress = false;
                ErrorHandler.Handle(ex, ErrorSeverity.Warning);
            }
        };

        FormClosed += (_, _) =>
        {
            gameAudioController.Dispose();
            windowSettingsTimer.Dispose();
            if (notifyIcon is not null)
            {
                notifyIcon.ContextMenuStrip?.Dispose();
                notifyIcon.Dispose();
            }
            applicationIcon.Dispose();
        };
    }

    private async Task StartPluginsAsync(WebView2 web)
    {
        try
        {
            await pluginManager.StartAsync();
            await web.CoreWebView2.ExecuteScriptAsync(
                "window.pluginUi.loadPlugins();");
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning);
        }
    }

    private void UpdateTrayIcon(bool enabled)
    {
        if (notifyIcon is null)
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open", null, (_, _) => RestoreFromTray());
            menu.Items.Add("Exit", null, (_, _) =>
            {
                isExiting = true;
                Close();
            });

            notifyIcon = new NotifyIcon
            {
                Icon = applicationIcon,
                Text = "System Game Manager",
                ContextMenuStrip = menu
            };
            notifyIcon.DoubleClick += (_, _) => RestoreFromTray();
        }

        notifyIcon.Visible = enabled;
    }

    internal void RestoreFromTray()
    {
        Show();
        Activate();
    }

    private void RestoreWindowSettings(UserEntity settings)
    {
        if (settings.WindowX is int x
            && settings.WindowY is int y
            && settings.WindowWidth is > 0 and int width
            && settings.WindowHeight is > 0 and int height)
        {
            var bounds = new Rectangle(x, y, width, height);
            if (!Screen.AllScreens.Any(screen => screen.WorkingArea.IntersectsWith(bounds)))
            {
                var area = Screen.PrimaryScreen?.WorkingArea ?? Screen.AllScreens[0].WorkingArea;
                width = Math.Min(width, area.Width);
                height = Math.Min(height, area.Height);
                bounds = new Rectangle(
                    Math.Clamp(x, area.Left, area.Right - width),
                    Math.Clamp(y, area.Top, area.Bottom - height),
                    width,
                    height);
            }

            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            WindowState = settings.IsWindowMaximized == true
                ? FormWindowState.Maximized
                : FormWindowState.Normal;
            return;
        }

        WindowState = FormWindowState.Maximized;
    }

    private void ScheduleWindowSettingsSave()
    {
        if (WindowState != FormWindowState.Minimized)
        {
            windowSettingsTimer.Stop();
            windowSettingsTimer.Start();
        }
    }

    private void SaveWindowSettings()
    {
        SaveWindowSettings(UserEntity.GetUser());
    }

    private void SaveWindowSettings(UserEntity settings)
    {
        if (WindowState == FormWindowState.Minimized)
        {
            return;
        }

        var bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        settings.WindowX = bounds.X;
        settings.WindowY = bounds.Y;
        settings.WindowWidth = bounds.Width;
        settings.WindowHeight = bounds.Height;
        settings.IsWindowMaximized = WindowState == FormWindowState.Maximized;
        UserEntity.SaveUser(settings);
    }

    private static void ConfigureLocalImageRequests(CoreWebView2 webView)
    {
        const string localImageUrlPattern = "https://local-image/*";

        webView.AddWebResourceRequestedFilter(localImageUrlPattern, CoreWebView2WebResourceContext.Image);
        webView.WebResourceRequested += (_, args) =>
        {
            var encodedPath = new Uri(args.Request.Uri).AbsolutePath.TrimStart('/');
            var imagePath = Uri.UnescapeDataString(encodedPath);

            if (!Path.IsPathFullyQualified(imagePath) || !File.Exists(imagePath))
            {
                args.Response = webView.Environment.CreateWebResourceResponse(
                    null,
                    404,
                    "Not Found",
                    "Content-Type: text/plain");
                return;
            }

            var stream = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            args.Response = webView.Environment.CreateWebResourceResponse(
                stream,
                200,
                "OK",
                $"Content-Type: {GetImageContentType(imagePath)}");
        };
    }

    private static async Task ConfigureWebViewDiagnostics(CoreWebView2 webView)
    {
        if (!string.Equals(GlobalConfig.Settings.AppConfig.Environment, "dev", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        webView.NavigationCompleted += (_, args) =>
        {
            if (!args.IsSuccess)
            {
                ErrorHandler.Log(
                    new InvalidOperationException($"WebView navigation failed: {args.WebErrorStatus}."),
                    ErrorSeverity.Error);
            }
        };
        webView.WebResourceResponseReceived += (_, args) =>
        {
            if (args.Response.StatusCode < 400
                || !Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out Uri? uri)
                || !(uri.Host.Equals("systemgamemanager", StringComparison.OrdinalIgnoreCase)
                    || uri.Host.StartsWith("plugin-", StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }

            ErrorHandler.Log(
                new InvalidOperationException(
                    $"WebView resource returned HTTP {args.Response.StatusCode}: {uri.AbsolutePath}"),
                ErrorSeverity.Warning);
        };

        await webView.AddScriptToExecuteOnDocumentCreatedAsync("""
            window.addEventListener("error", event => {
                window.chrome.webview.postMessage({
                    action: "frontendError",
                    data: {
                        Message: event.message,
                        Source: event.filename,
                        LineNumber: event.lineno
                    }
                });
            });
            window.addEventListener("unhandledrejection", event => {
                const reason = event.reason;
                window.chrome.webview.postMessage({
                    action: "frontendError",
                    data: {
                        Message: reason instanceof Error ? (reason.stack || reason.message) : String(reason),
                        Source: window.location.href,
                        LineNumber: 0
                    }
                });
            });
            """);
    }

    private static string GetImageContentType(string path)
    {
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".bmp" => "image/bmp",
            ".gif" => "image/gif",
            ".jpeg" or ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
    }
}