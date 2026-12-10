namespace SystemGameManager.Games.Controller;

using SystemGameManager.AudioManager.Entity;
using SystemGameManager.Games.Service;

internal sealed class GameAudioController : IDisposable
{
    private readonly GameAudioMonitoringService gameMonitoringService;

    private bool disposed;

    public GameAudioController(ActiveGameStateService activeGameState)
    {
        gameMonitoringService = new GameAudioMonitoringService(activeGameState);
        gameMonitoringService.StartAudioMonitoring();
    }

    public void UpdateDynamicAudioSettings(DynamicAudioSettings settings)
    {
        gameMonitoringService.UpdateDynamicAudioSettings(settings);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        gameMonitoringService.Dispose();
        disposed = true;
    }
}