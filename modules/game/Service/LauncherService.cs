namespace SystemGameManager.Games.Service;

using Microsoft.Win32;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Security;
using System.Text.Json;
using SystemGameManager.Games.Entity;

class LauncherService
{
    public void SetKnownLaunchers()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "assets", "game", "knownLaunchers.json");
        string json = File.ReadAllText(path);
        Launcher.KnownLaunchers = JsonSerializer.Deserialize<Launcher[]>(json);
    }

    public void SetInstalledLaunchers()
    {
        if(Launcher.KnownLaunchers is null){
            Launcher.InstalledLaunchers = null;
            return;
        }
    
        List<Launcher> installedLaunchers = new();
        foreach (var knownLauncher in Launcher.KnownLaunchers)
        {
            if (!IsInstalledLauncher(knownLauncher))
                continue;
            installedLaunchers.Add(knownLauncher);
        }

        Launcher.InstalledLaunchers = installedLaunchers.ToArray();
        SetInstallPath();
        SetLibraryFolderPath();
    }

    private static bool IsInstalledLauncher(Launcher knownLauncher)
    {
        foreach (var regPath in Launcher.RegistryUninstallPaths)
        {
            using var key = Registry.LocalMachine.OpenSubKey(regPath);
            if (key == null) continue;

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(subKeyName);
                if (subKey == null) continue;

                string? displayName = subKey.GetValue("DisplayName") as string;
                if (!string.IsNullOrEmpty(displayName) &&
                    displayName.Contains(knownLauncher.SearchName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void SetInstallPath()
    {
        if(Launcher.InstalledLaunchers is null) return;
        foreach(var installedLauncher in Launcher.InstalledLaunchers)
        {
            string installPath = ResolveInstallPath(installedLauncher) ?? "nothing found";
            installedLauncher.InstallPath = installPath;
            installedLauncher.IconBase64 = ResolveLauncherIcon(installedLauncher);
        }
    }

    private static IEnumerable<string> FindRegistryIconPaths(Launcher launcher)
    {
        var paths = new List<string>();
        foreach (var regPath in Launcher.RegistryUninstallPaths)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(regPath);
                if (key == null) continue;

                foreach (var subKeyName in key.GetSubKeyNames())
                {
                    using var subKey = key.OpenSubKey(subKeyName);
                    string? displayName = subKey?.GetValue("DisplayName") as string;
                    if (string.IsNullOrEmpty(displayName) ||
                        !displayName.Contains(launcher.SearchName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string? path = ParseDisplayIconPath(subKey?.GetValue("DisplayIcon") as string);
                    if (path != null && File.Exists(path))
                        paths.Add(path);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
            {
                mlog($"Could not read launcher icons from registry '{regPath}': {exception.Message}");
            }
        }

        return paths;
    }

    private static string? ParseDisplayIconPath(string? displayIcon)
    {
        if (string.IsNullOrWhiteSpace(displayIcon))
            return null;

        string path = displayIcon.Trim();
        int comma = path.LastIndexOf(',');
        if (comma >= 0 && int.TryParse(path.AsSpan(comma + 1).Trim(), out _))
            path = path[..comma].TrimEnd();

        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if (!Path.IsPathFullyQualified(path) ||
            !string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase))
            return null;

        return path;
    }

    private static IEnumerable<string> FindLauncherExePaths(Launcher launcher)
    {
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in FindRegistryIconPaths(launcher))
        {
            if (seenPaths.Add(path))
                yield return path;
        }

        string exeFileName = Path.GetFileName(launcher.StdInstallPath);
        if (!string.IsNullOrEmpty(exeFileName) && Directory.Exists(launcher.InstallPath))
        {
            var directories = new Queue<string>();
            directories.Enqueue(launcher.InstallPath);
            while (directories.Count > 0)
            {
                string directory = directories.Dequeue();
                string candidate = Path.Combine(directory, exeFileName);
                if (File.Exists(candidate) && seenPaths.Add(candidate))
                    yield return candidate;

                string[] children;
                try
                {
                    children = Directory.GetDirectories(directory, "*", new EnumerationOptions
                    {
                        AttributesToSkip = FileAttributes.ReparsePoint,
                        IgnoreInaccessible = false
                    });
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SecurityException)
                {
                    mlog($"Could not search launcher directory '{directory}': {exception.Message}");
                    continue;
                }

                Array.Sort(children, StringComparer.OrdinalIgnoreCase);
                foreach (string child in children)
                    directories.Enqueue(child);
            }
        }

        if (File.Exists(launcher.StdInstallPath) && seenPaths.Add(launcher.StdInstallPath))
            yield return launcher.StdInstallPath;
    }

    private static string? ResolveLauncherIcon(Launcher launcher)
    {
        foreach (string exePath in FindLauncherExePaths(launcher))
        {
            try
            {
                using var icon = Icon.ExtractAssociatedIcon(exePath);
                if (icon is null)
                {
                    mlog($"Could not extract launcher icon from '{exePath}'.");
                    continue;
                }

                using var bitmap = icon.ToBitmap();
                using var memoryStream = new MemoryStream();
                bitmap.Save(memoryStream, ImageFormat.Png);
                return $"data:image/png;base64,{Convert.ToBase64String(memoryStream.ToArray())}";
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception or ExternalException)
            {
                mlog($"Could not extract launcher icon from '{exePath}': {exception.Message}");
            }
        }

        return null;
    }

    private static string? ResolveInstallPath(Launcher launcher)
    {
        // 1. Direkter Registry-Key, falls im JSON angegeben (z. B. Steam)
        if (!string.IsNullOrEmpty(launcher.DirectRegistryKey))
        {
            using var directKey = Registry.LocalMachine.OpenSubKey(launcher.DirectRegistryKey);
            string? directPath = directKey?.GetValue("InstallPath") as string;
            if (!string.IsNullOrEmpty(directPath))
                return directPath;
        }

        // 2. Registry: InstallLocation aus dem Uninstall-Schlüssel lesen
        foreach (var regPath in Launcher.RegistryUninstallPaths)
        {
            using var key = Registry.LocalMachine.OpenSubKey(regPath);
            if (key == null) continue;

            foreach (var subKeyName in key.GetSubKeyNames())
            {
                using var subKey = key.OpenSubKey(subKeyName);
                if (subKey == null) continue;

                string? displayName = subKey.GetValue("DisplayName") as string;
                if (!string.IsNullOrEmpty(displayName) &&
                    displayName.Contains(launcher.SearchName, StringComparison.OrdinalIgnoreCase))
                {
                    string? installLocation = subKey.GetValue("InstallLocation") as string;
                    if (!string.IsNullOrEmpty(installLocation))
                        return installLocation;
                    break;
                }
            }
        }

        // 3. Fallback: übergeordnetes Verzeichnis des Standard-Installationspfads prüfen
        string stdDir = Path.GetDirectoryName(launcher.StdInstallPath) ?? launcher.InstallPath;
        if (Directory.Exists(stdDir))
            return stdDir;

        // 4. Letzter Fallback: Standard-Installationspfad aus JSON
        return null;
    }

    private static void SetLibraryFolderPath()
    {
        if(Launcher.InstalledLaunchers is null) return;
        foreach(var launcher in Launcher.InstalledLaunchers)
        {
            string installPath = launcher.InstallPath;
            string[] libraryFolderPaths = ResolveLibraryFolderPath(launcher, installPath);
            launcher.GameFolderPath = [.. libraryFolderPaths
                .Select(path => Path.Combine(path, launcher.StdGameFoldersPath))
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }
    }

    private static string[] ResolveLibraryFolderPath(Launcher launcher, string installPath)
    {
        if (string.IsNullOrEmpty(installPath))
            return [];
        if (string.IsNullOrEmpty(launcher.StdLibraryFilePath))
            return [installPath];
        
        var vdfPath = Path.Combine(installPath, launcher.StdLibraryFilePath);
        if (!File.Exists(vdfPath))
            return [installPath];

        var vdfData = LauncherVdfService.LoadVdfAsArray(vdfPath);
        if (vdfData == null)
            return [installPath];

        var folderPaths = LauncherVdfService.GetLibraryFolderPathFromVdf(vdfData);
        return folderPaths.Length > 0 ? folderPaths : [installPath];
    }
}