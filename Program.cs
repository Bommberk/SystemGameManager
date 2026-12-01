namespace SystemGameManager;

using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SystemGameManager.AudioManager.Controller;
using SystemGameManager.Database.Controller;
using SystemGameManager.Games.Controller;
using SystemGameManager.Games.Entity;
using SystemGameManager.Handler;
using SystemGameManager.Service;
using SystemGameManager.View2;
using SystemGameManager.Events;
using SystemGameManager.Games.Service;
using UserEntity = SystemGameManager.User.Entity.User;
using Velopack;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        #if DEBUG
        new GlobalDevConfig();
        #else
        // Autostart launches with System32 as working directory
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        #endif

        try
        {
            VelopackApp.Build().Run();
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Fatal);
        }

        ErrorHandler.Register();

        try
        {
            ApplicationConfiguration.Initialize();
            using var activationWindow = new SingleInstanceWindow();
            using var mutex = new Mutex(true, @"Local\SystemGameManager.SingleInstance", out var isFirstInstance);
            if (!isFirstInstance)
            {
                SingleInstanceWindow.ActivateExisting();
                return;
            }

            StartApplication(args, activationWindow);
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Fatal);
        }
    }

    private static void StartApplication(string[] args, SingleInstanceWindow activationWindow)
    {
        var isConsole = args.Length > 0 && args[0] == "--console";
        var startInBackground = args.Any(arg => string.Equals(arg, "--background", StringComparison.OrdinalIgnoreCase));
        if (!isConsole && !startInBackground)
        {
            RunWithStartupWindow(args, activationWindow);
            return;
        }

        new Updater().AutoUpdate().GetAwaiter().GetResult();

        if (isConsole)
        {
            RunConsole(activationWindow);
        }
        else
        {
            PrepareApplication(args);
            RunForm(startInBackground, activationWindow);
        }
    }

    private static void RunConsole(SingleInstanceWindow activationWindow)
    {
        WriteInfo();

        Console.WriteLine("Audio-Monitoring läuft. Mit Strg+C beenden.");
        var eventBus = new EventBus();
        var activeGameState = new ActiveGameStateService(eventBus);
        var pluginManager = new SystemGameManager.PluginManager.PluginManager(
            GlobalConfig.Settings.AppConfig.Version,
            eventBus,
            activeGameState);
        var gameAudioController = new GameAudioController(activeGameState);

        Console.CancelKeyPress += (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            Application.Exit();
        };

        // Plugins may own windows that require this thread's message loop.
        SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        activationWindow.Ready();
        EventHandler? startPluginsHandler = null;
        startPluginsHandler = async (_, _) =>
        {
            Application.Idle -= startPluginsHandler;
            try
            {
                await pluginManager.StartAsync();
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning);
            }
        };
        Application.Idle += startPluginsHandler;

        try
        {
            Application.Run();
        }
        finally
        {
            pluginManager.DisposeAsync().AsTask().GetAwaiter().GetResult();
            gameAudioController.Dispose();
        }
    }

    private static void RunForm(bool startInBackground, SingleInstanceWindow activationWindow)
    {
        var form = new MainForm(startInBackground);
        form.Shown += (_, _) => activationWindow.Ready();
        Application.Run(form);
    }

    private static void RunWithStartupWindow(string[] args, SingleInstanceWindow activationWindow)
    {
        var startupForm = CreateStartupForm(out var statusLabel);
        using var context = new ApplicationContext(startupForm);
        Task? smartHomeTask = null;
        var currentStatus = "Starting System Game Manager...";

        void SetStatus(string status)
        {
            currentStatus = status;
            statusLabel.Text = status + (smartHomeTask is { IsCompleted: false }
                ? "\nSending startup information to smart home..."
                : "");
            statusLabel.Refresh();
        }

        async Task ObserveSmartHomeAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            }
            finally
            {
                if (!startupForm.IsDisposed)
                    SetStatus(currentStatus);
            }
        }

        startupForm.Shown += (_, _) => activationWindow.Ready();
        startupForm.Shown += async (_, _) =>
        {
            try
            {
                await new Updater().AutoUpdate(SetStatus);
                SetStatus("Preparing application...");
                await Task.Run(() => PrepareApplication(args, task => smartHomeTask = task));

                SetStatus("Loading user settings...");
                if (smartHomeTask is not null)
                    _ = ObserveSmartHomeAsync(smartHomeTask);
                var userSettings = await Task.Run(UserEntity.GetUser);
                SetStatus("Initializing application interface...");
                var mainForm = new MainForm(userSettings: userSettings);
                mainForm.Opacity = 0;
                mainForm.Show();
                await mainForm.Initialization;

                mainForm.Opacity = 1;
                context.MainForm = mainForm;
                startupForm.Close();
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Fatal);
            }
        };

        Application.Run(context);
    }

    private static void PrepareApplication(string[] args, Action<Task>? onSmartHomeStarted = null)
    {
        if (GlobalConfig.Settings.AppConfig.Environment != "dev")
        {
            WriteInfo();
            try
            {
                // var smarthomeApi = new SmarthomeApi();
                // smarthomeApi.SendDeviceInfoAsync();
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning);
            }
        }
        else if (args.Length > 0 && args[0] == "--infos")
        {
            WriteInfo();
        }
    }

    private static Form CreateStartupForm(out Label statusLabel)
    {
        var form = new Form
        {
            Text = "System Game Manager",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ControlBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(420, 110)
        };
        statusLabel = new Label
        {
            Text = "Starting System Game Manager...",
            Location = new Point(20, 15),
            Size = new Size(380, 45)
        };
        form.Controls.Add(statusLabel);
        form.Controls.Add(new ProgressBar
        {
            Location = new Point(20, 70),
            Size = new Size(380, 20),
            Style = ProgressBarStyle.Marquee
        });
        return form;
    }

    private static void WriteHeadline()
    {
        Console.ForegroundColor = ConsoleColor.Blue;
        Console.WriteLine("==============================");
        Console.WriteLine("        INFORMATIONEN!        ");
        Console.WriteLine("==============================");
        Console.ResetColor();
    }

    private static void WriteInfo()
    {
        var dbController = new DatabaseController();
        var gameInfo = new GameInfoController();

        WriteHeadline();

        Game.WriteGamesFromDatabase();
    }
}