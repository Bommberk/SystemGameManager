namespace SystemGameManager.Games.Controller;

using SystemGameManager.Games.Service;

internal sealed class GameAudioController : IDisposable
{
    private readonly GameAudioMonitoringService gameMonitoringService;

    private bool disposed;

    public GameAudioController()
    {
        gameMonitoringService = new GameAudioMonitoringService();
        gameMonitoringService.StartAudioMonitoring();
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