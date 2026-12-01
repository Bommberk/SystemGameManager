namespace SystemGameManager.PluginManager;

using System.Text.Json;
using SystemGameManager.Events;
using SystemGameManager.Games.Service;
using SystemGameManager.Handler;

public sealed class PluginManager : IAsyncDisposable
{
    private const string ManifestFileName = "plugin.json";
    public const string CurrentApiVersion = "1.0";
    public const string UiEntryScript = "router.js";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly SemaphoreSlim operationGate = new(1, 1);
    private readonly object entriesLock = new();
    private readonly object loadedPluginsLock = new();
    private readonly Dictionary<string, PluginEntry> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, LoadedPlugin> loadedPlugins = new(StringComparer.OrdinalIgnoreCase);
    private readonly PluginLoader loader = new();
    private readonly string pluginsDirectory;
    private readonly string pluginDataDirectory;
    private readonly string enabledStateFilePath;
    private readonly Version applicationVersion;
    private readonly IEventBus eventBus;
    private readonly IActiveGameStateSource activeGameState;
    private Dictionary<string, bool> enabledOverrides = new(StringComparer.OrdinalIgnoreCase);
    private bool isStarted;
    private bool isDisposed;

    public PluginManager(
        string applicationVersion,
        IEventBus eventBus,
        IActiveGameStateSource activeGameState,
        string? pluginsDirectory = null,
        string? pluginDataDirectory = null,
        string? enabledStateFilePath = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationVersion);
        if (!Version.TryParse(applicationVersion, out Version? parsedVersion))
        {
            throw new ArgumentException("The application version must be a valid .NET version.", nameof(applicationVersion));
        }

        this.applicationVersion = parsedVersion;
        this.eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        this.activeGameState = activeGameState ?? throw new ArgumentNullException(nameof(activeGameState));

        string appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SystemGameManager");

        this.pluginsDirectory = Path.GetFullPath(
            pluginsDirectory ?? Path.Combine(appDataDirectory, "Plugins"));
        this.pluginDataDirectory = Path.GetFullPath(
            pluginDataDirectory ?? Path.Combine(appDataDirectory, "PluginData"));
        this.enabledStateFilePath = Path.GetFullPath(
            enabledStateFilePath ?? Path.Combine(appDataDirectory, "plugin-settings.json"));
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await operationGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            if (isStarted)
            {
                return;
            }

            Directory.CreateDirectory(pluginsDirectory);
            enabledOverrides = ReadEnabledOverrides();

            try
            {
                foreach (string pluginDirectory in Directory.EnumerateDirectories(pluginsDirectory)
                             .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await DiscoverAndStartPluginAsync(pluginDirectory, cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                foreach (PluginEntry entry in GetEntrySnapshot().Reverse())
                {
                    await StopPluginAsync(entry, CancellationToken.None, shuttingDown: true);
                }

                lock (entriesLock)
                {
                    entries.Clear();
                }

                throw;
            }

            isStarted = true;
        }
        finally
        {
            operationGate.Release();
        }
    }

    public IReadOnlyList<PluginInfo> GetPlugins()
    {
        lock (entriesLock)
        {
            return entries.Values
                .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .Select(ToInfo)
                .ToArray();
        }
    }

    public TPlugin? GetPlugin<TPlugin>(string pluginId)
        where TPlugin : class, IPlugin
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        lock (loadedPluginsLock)
        {
            return loadedPlugins.TryGetValue(pluginId, out LoadedPlugin? loadedPlugin)
                ? loadedPlugin.Instance as TPlugin
                : null;
        }
    }

    public string? GetPluginDirectory(string pluginId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        lock (entriesLock)
        {
            return entries.TryGetValue(pluginId, out PluginEntry? entry)
                ? entry.Directory
                : null;
        }
    }

    public IReadOnlyList<(string Id, string Directory)> GetPluginUiDirectories()
    {
        var plugins = new List<(string Id, string Directory)>();
        if (!Directory.Exists(pluginsDirectory))
        {
            return plugins;
        }

        foreach (string directory in Directory.EnumerateDirectories(pluginsDirectory)
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(Path.Combine(directory, "view", "assets", "script", UiEntryScript)))
            {
                continue;
            }

            try
            {
                PluginManifest manifest = ReadAndValidateManifest(directory);
                plugins.Add((manifest.Id, directory));
            }
            catch (Exception ex)
            {
                ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
            }
        }

        return plugins;
    }

    public async Task<PluginInfo> SetEnabledAsync(
        string pluginId,
        bool isEnabled,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        await operationGate.WaitAsync(cancellationToken);
        try
        {
            ThrowIfDisposed();
            if (!isStarted)
            {
                throw new InvalidOperationException("The plugin manager has not been started.");
            }

            PluginEntry entry;
            lock (entriesLock)
            {
                if (!entries.TryGetValue(pluginId, out entry!))
                {
                    throw new KeyNotFoundException($"Plugin '{pluginId}' is not installed.");
                }
            }

            if (entry.Manifest is null)
            {
                throw new InvalidOperationException($"Plugin '{pluginId}' has an invalid manifest and cannot be changed.");
            }

            if (entry.IsEnabled == isEnabled && (!isEnabled || IsPluginLoaded(entry.Id)))
            {
                return ToInfo(entry);
            }

            var updatedOverrides = new Dictionary<string, bool>(enabledOverrides, StringComparer.OrdinalIgnoreCase)
            {
                [entry.Id] = isEnabled
            };
            await SaveEnabledOverridesAsync(updatedOverrides, cancellationToken);
            enabledOverrides = updatedOverrides;
            lock (entriesLock)
            {
                entry.IsEnabled = isEnabled;
            }

            if (isEnabled)
            {
                await StartPluginAsync(entry, cancellationToken);
            }
            else
            {
                await StopPluginAsync(entry, cancellationToken, shuttingDown: false);
            }

            return ToInfo(entry);
        }
        finally
        {
            operationGate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await operationGate.WaitAsync();
        try
        {
            if (isDisposed)
            {
                return;
            }

            foreach (PluginEntry entry in GetEntrySnapshot().Reverse())
            {
                await StopPluginAsync(entry, CancellationToken.None, shuttingDown: true);
            }

            isDisposed = true;
        }
        finally
        {
            operationGate.Release();
        }
    }

    private async Task DiscoverAndStartPluginAsync(string pluginDirectory, CancellationToken cancellationToken)
    {
        string directoryName = Path.GetFileName(pluginDirectory);
        PluginEntry? entry = null;
        try
        {
            PluginManifest manifest = ReadAndValidateManifest(pluginDirectory);
            entry = new PluginEntry(pluginDirectory, manifest)
            {
                IsEnabled = enabledOverrides.TryGetValue(manifest.Id, out bool enabled)
                    ? enabled
                    : true,
                Status = PluginRuntimeStatus.Disabled
            };

            lock (entriesLock)
            {
                if (entries.ContainsKey(manifest.Id))
                {
                    throw new InvalidDataException($"More than one plugin uses the ID '{manifest.Id}'.");
                }

                entries.Add(manifest.Id, entry);
            }

            if (entry.IsEnabled)
            {
                await StartPluginAsync(entry, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (entry is null)
            {
                entry = new PluginEntry(pluginDirectory, manifest: null)
                {
                    Id = directoryName,
                    Name = directoryName,
                    IsEnabled = false,
                    Status = PluginRuntimeStatus.Failed,
                    Error = ex.Message
                };

                lock (entriesLock)
                {
                    if (!entries.ContainsKey(entry.Id))
                    {
                        entries.Add(entry.Id, entry);
                    }
                }
            }
            else
            {
                SetFailure(entry, ex);
            }

            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
    }

    private PluginManifest ReadAndValidateManifest(string pluginDirectory)
    {
        string manifestPath = Path.Combine(pluginDirectory, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException($"Plugin manifest '{ManifestFileName}' was not found.", manifestPath);
        }

        PluginManifest manifest = JsonSerializer.Deserialize<PluginManifest>(
                File.ReadAllText(manifestPath),
                JsonOptions)
            ?? throw new InvalidDataException($"Plugin manifest '{manifestPath}' is empty or invalid.");

        if (!IsValidPluginId(manifest.Id))
        {
            throw new InvalidDataException($"Plugin ID '{manifest.Id}' contains unsupported characters.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name)
            || string.IsNullOrWhiteSpace(manifest.Description)
            || string.IsNullOrWhiteSpace(manifest.Author)
            || string.IsNullOrWhiteSpace(manifest.Version)
            || string.IsNullOrWhiteSpace(manifest.ApiVersion)
            || string.IsNullOrWhiteSpace(manifest.MinCoreVersion)
            || string.IsNullOrWhiteSpace(manifest.EntryAssembly)
            || string.IsNullOrWhiteSpace(manifest.EntryType))
        {
            throw new InvalidDataException(
                $"Plugin manifest '{manifestPath}' is missing one or more required fields.");
        }

        if (!Version.TryParse(manifest.Version, out _))
        {
            throw new InvalidDataException($"Plugin '{manifest.Id}' has an invalid Version value.");
        }

        if (!Version.TryParse(manifest.ApiVersion, out Version? apiVersion)
            || apiVersion != Version.Parse(CurrentApiVersion))
        {
            throw new InvalidDataException(
                $"Plugin '{manifest.Id}' requires plugin API {manifest.ApiVersion}; this application supports {CurrentApiVersion}.");
        }

        if (!Version.TryParse(manifest.MinCoreVersion, out Version? minCoreVersion))
        {
            throw new InvalidDataException($"Plugin '{manifest.Id}' has an invalid MinCoreVersion value.");
        }

        if (minCoreVersion > applicationVersion)
        {
            throw new InvalidDataException(
                $"Plugin '{manifest.Id}' requires System Game Manager {minCoreVersion} or newer; this version is {applicationVersion}.");
        }

        string assemblyPath = ResolvePluginFilePath(pluginDirectory, manifest.EntryAssembly, nameof(manifest.EntryAssembly));
        if (!string.Equals(Path.GetExtension(assemblyPath), ".dll", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("EntryAssembly must point to a .dll file.");
        }

        return manifest;
    }

    private static string ResolvePluginFilePath(string pluginDirectory, string relativePath, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new InvalidDataException($"Plugin manifest field '{fieldName}' must not be empty.");
        }

        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException($"Plugin manifest field '{fieldName}' must be a relative path inside the plugin folder.");
        }

        string root = Path.GetFullPath(pluginDirectory);
        string assemblyPath = Path.GetFullPath(Path.Combine(root, relativePath));
        string relativeAssemblyPath = Path.GetRelativePath(root, assemblyPath);
        if (relativeAssemblyPath == ".."
            || relativeAssemblyPath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || Path.IsPathRooted(relativeAssemblyPath))
        {
            throw new InvalidDataException($"Plugin manifest field '{fieldName}' must point to a file inside the plugin folder.");
        }

        if (!File.Exists(assemblyPath))
        {
            throw new FileNotFoundException($"Plugin file '{relativePath}' was not found.", assemblyPath);
        }

        return assemblyPath;
    }

    private async Task StartPluginAsync(PluginEntry entry, CancellationToken cancellationToken)
    {
        LoadedPlugin? loadedPlugin = null;
        try
        {
            PluginManifest manifest = entry.Manifest
                ?? throw new InvalidOperationException($"Plugin '{entry.Id}' has no valid manifest.");

            string dataDirectory = Path.Combine(pluginDataDirectory, manifest.Id);
            Directory.CreateDirectory(dataDirectory);
            loadedPlugin = loader.Load(entry.Directory, manifest);
            await loadedPlugin.Instance.StartAsync(
                new PluginContext(manifest.Id, dataDirectory, eventBus, activeGameState),
                cancellationToken);

            lock (loadedPluginsLock)
            {
                loadedPlugins.Add(entry.Id, loadedPlugin);
            }
            loadedPlugin = null;
            SetStatus(entry, PluginRuntimeStatus.Running, error: null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (loadedPlugin is not null)
            {
                await CleanupFailedStartAsync(loadedPlugin);
            }

            throw;
        }
        catch (Exception ex)
        {
            if (loadedPlugin is not null)
            {
                await CleanupFailedStartAsync(loadedPlugin);
            }

            SetFailure(entry, ex);
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
    }

    private async Task CleanupFailedStartAsync(LoadedPlugin loadedPlugin)
    {
        try
        {
            await loadedPlugin.Instance.StopAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
        finally
        {
            loadedPlugin.Unload();
        }
    }

    private async Task StopPluginAsync(
        PluginEntry entry,
        CancellationToken cancellationToken,
        bool shuttingDown)
    {
        LoadedPlugin? loadedPlugin;
        lock (loadedPluginsLock)
        {
            loadedPlugins.Remove(entry.Id, out loadedPlugin);
        }

        if (loadedPlugin is null)
        {
            if (!shuttingDown && !entry.IsEnabled)
            {
                SetStatus(entry, PluginRuntimeStatus.Disabled, error: null);
            }

            return;
        }

        Exception? stopError = null;
        try
        {
            await loadedPlugin.Instance.StopAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            stopError = ex;
            ErrorHandler.Handle(ex, ErrorSeverity.Warning, showDialog: false);
        }
        finally
        {
            loadedPlugin.Unload();
        }

        if (stopError is not null)
        {
            SetFailure(entry, stopError);
        }
        else
        {
            SetStatus(
                entry,
                shuttingDown ? PluginRuntimeStatus.Stopped : PluginRuntimeStatus.Disabled,
                error: null);
        }
    }

    private bool IsPluginLoaded(string pluginId)
    {
        lock (loadedPluginsLock)
        {
            return loadedPlugins.ContainsKey(pluginId);
        }
    }

    private Dictionary<string, bool> ReadEnabledOverrides()
    {
        if (!File.Exists(enabledStateFilePath))
        {
            return new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, bool> storedSettings = JsonSerializer.Deserialize<Dictionary<string, bool>>(
                File.ReadAllText(enabledStateFilePath),
                JsonOptions)
            ?? throw new InvalidDataException($"Plugin settings file '{enabledStateFilePath}' is empty or invalid.");

        return new Dictionary<string, bool>(storedSettings, StringComparer.OrdinalIgnoreCase);
    }

    private async Task SaveEnabledOverridesAsync(
        Dictionary<string, bool> overrides,
        CancellationToken cancellationToken)
    {
        string? settingsDirectory = Path.GetDirectoryName(enabledStateFilePath);
        if (string.IsNullOrEmpty(settingsDirectory))
        {
            throw new InvalidOperationException("The plugin settings file must have a parent directory.");
        }

        Directory.CreateDirectory(settingsDirectory);
        string temporaryPath = enabledStateFilePath + ".tmp";
        string json = JsonSerializer.Serialize(overrides, JsonOptions);
        await File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
        File.Move(temporaryPath, enabledStateFilePath, overwrite: true);
    }

    private PluginEntry[] GetEntrySnapshot()
    {
        lock (entriesLock)
        {
            return entries.Values.ToArray();
        }
    }

    private void SetStatus(PluginEntry entry, PluginRuntimeStatus status, string? error)
    {
        lock (entriesLock)
        {
            entry.Status = status;
            entry.Error = error;
        }
    }

    private void SetFailure(PluginEntry entry, Exception exception)
    {
        lock (entriesLock)
        {
            entry.Status = PluginRuntimeStatus.Failed;
            entry.Error = exception.Message;
        }
    }

    private static PluginInfo ToInfo(PluginEntry entry)
    {
        return new PluginInfo(
            entry.Id,
            entry.Name,
            entry.Manifest?.Description ?? string.Empty,
            entry.Manifest?.Author ?? string.Empty,
            entry.Manifest?.Version ?? string.Empty,
            entry.Manifest?.ApiVersion ?? string.Empty,
            entry.Manifest?.MinCoreVersion ?? string.Empty,
            entry.IsEnabled,
            entry.Status,
            entry.Error);
    }

    private static bool IsValidPluginId(string pluginId)
    {
        return !string.IsNullOrWhiteSpace(pluginId)
            && pluginId != "."
            && pluginId != ".."
            && pluginId.All(character =>
                char.IsAsciiLetterOrDigit(character)
                || character is '.' or '-' or '_');
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(isDisposed, this);
    }

    private sealed class PluginEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Directory { get; }
        public PluginManifest? Manifest { get; }
        public bool IsEnabled { get; set; }
        public PluginRuntimeStatus Status { get; set; }
        public string? Error { get; set; }

        public PluginEntry(string directory, PluginManifest? manifest)
        {
            Directory = directory;
            Manifest = manifest;
            Id = manifest?.Id ?? Path.GetFileName(directory);
            Name = manifest?.Name ?? Id;
        }
    }
}