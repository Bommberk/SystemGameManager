namespace SystemGameManager.PluginManager;

using System.Reflection;
using System.Runtime.Loader;

internal sealed class PluginLoader
{
    public LoadedPlugin Load(string pluginDirectory, PluginManifest manifest)
    {
        string assemblyPath = ResolvePluginPath(pluginDirectory, manifest.EntryAssembly);
        if (!File.Exists(assemblyPath))
        {
            throw new FileNotFoundException(
                $"Plugin entry assembly '{manifest.EntryAssembly}' was not found.",
                assemblyPath);
        }

        var loadContext = new PluginAssemblyLoadContext(assemblyPath);
        try
        {
            Assembly assembly = loadContext.LoadFromAssemblyPath(assemblyPath);
            Type? pluginType = assembly.GetType(manifest.EntryType, throwOnError: false, ignoreCase: false);
            if (pluginType is null)
            {
                throw new InvalidDataException(
                    $"Plugin entry type '{manifest.EntryType}' was not found in '{manifest.EntryAssembly}'.");
            }

            if (!typeof(IPlugin).IsAssignableFrom(pluginType)
                || !pluginType.IsClass
                || pluginType.IsAbstract
                || pluginType.ContainsGenericParameters)
            {
                throw new InvalidDataException(
                    $"Plugin entry type '{manifest.EntryType}' must be a non-abstract class implementing {nameof(IPlugin)}.");
            }

            if (pluginType.GetConstructor(Type.EmptyTypes) is null)
            {
                throw new InvalidDataException(
                    $"Plugin entry type '{manifest.EntryType}' must have a public parameterless constructor.");
            }

            var instance = Activator.CreateInstance(pluginType) as IPlugin
                ?? throw new InvalidDataException($"Plugin entry type '{manifest.EntryType}' could not be instantiated.");

            return new LoadedPlugin(instance, loadContext);
        }
        catch
        {
            loadContext.Unload();
            throw;
        }
    }

    private static string ResolvePluginPath(string pluginDirectory, string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException("The plugin entry assembly path must be relative to the plugin directory.");
        }

        string root = Path.GetFullPath(pluginDirectory);
        string assemblyPath = Path.GetFullPath(Path.Combine(root, relativePath));
        string relativeAssemblyPath = Path.GetRelativePath(root, assemblyPath);

        if (relativeAssemblyPath == ".."
            || relativeAssemblyPath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || Path.IsPathRooted(relativeAssemblyPath))
        {
            throw new InvalidDataException("The plugin entry assembly must be inside the plugin directory.");
        }

        if (!string.Equals(Path.GetExtension(assemblyPath), ".dll", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The plugin entry assembly must be a .dll file.");
        }

        return assemblyPath;
    }

    private sealed class PluginAssemblyLoadContext : AssemblyLoadContext
    {
        private readonly AssemblyDependencyResolver dependencyResolver;
        private readonly Assembly hostAssembly = typeof(IPlugin).Assembly;

        public PluginAssemblyLoadContext(string pluginAssemblyPath)
            : base($"Plugin:{Path.GetFileName(Path.GetDirectoryName(pluginAssemblyPath))}", isCollectible: true)
        {
            dependencyResolver = new AssemblyDependencyResolver(pluginAssemblyPath);
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (string.Equals(
                    assemblyName.Name,
                    hostAssembly.GetName().Name,
                    StringComparison.OrdinalIgnoreCase))
            {
                return hostAssembly;
            }

            string? assemblyPath = dependencyResolver.ResolveAssemblyToPath(assemblyName);
            return assemblyPath is null ? null : LoadFromAssemblyPath(assemblyPath);
        }

        protected override IntPtr LoadUnmanagedDll(string unmanagedDllName)
        {
            string? libraryPath = dependencyResolver.ResolveUnmanagedDllToPath(unmanagedDllName);
            return libraryPath is null ? IntPtr.Zero : LoadUnmanagedDllFromPath(libraryPath);
        }
    }
}

internal sealed class LoadedPlugin
{
    private readonly AssemblyLoadContext loadContext;

    public IPlugin Instance { get; }

    public LoadedPlugin(IPlugin instance, AssemblyLoadContext loadContext)
    {
        Instance = instance;
        this.loadContext = loadContext;
    }

    public void Unload()
    {
        loadContext.Unload();
    }
}