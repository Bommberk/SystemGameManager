namespace SystemGameManager.Service;

using Velopack;
using Velopack.Sources;
using System;
using System.Threading.Tasks;
using SystemGameManager.Handler;

public class Updater
{
    public async Task AutoUpdate(Action<string>? reportStatus = null)
    {
        try
        {
            var repoUrl = GlobalConfig.Settings.AppConfig.RepositoryUrl;
            var state = GlobalConfig.Settings.AppConfig.State;
            var isStable = string.IsNullOrWhiteSpace(state) || state.Equals("stable", StringComparison.OrdinalIgnoreCase);
            var source = new GithubSource(repoUrl, null, !isStable);
            var mgr = new UpdateManager(source);

            if (!mgr.IsInstalled)
                return;

            reportStatus?.Invoke("Checking for updates...");
            var update = await mgr.CheckForUpdatesAsync();

            if (update == null)
                return;

            reportStatus?.Invoke("Downloading update...");
            await mgr.DownloadUpdatesAsync(update);
            reportStatus?.Invoke("Applying update and restarting...");
            mgr.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            ErrorHandler.Handle(ex, ErrorSeverity.Warning);
        }
    }
}