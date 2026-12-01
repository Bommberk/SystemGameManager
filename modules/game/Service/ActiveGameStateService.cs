namespace SystemGameManager.Games.Service;

using SystemGameManager.Events;
using SystemGameManager.Games.Event;
using SystemGameManager.Games.Entity;

public sealed class ActiveGameStateService : IActiveGameStateSource
{
    private readonly object stateLock = new();
    private readonly IEventBus eventBus;
    private ActiveGameState? current;
    private long revision;

    public ActiveGameStateService(IEventBus eventBus)
    {
        this.eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
    }

    public ActiveGameStateSnapshot Snapshot
    {
        get
        {
            lock (stateLock)
            {
                return new ActiveGameStateSnapshot(current, revision);
            }
        }
    }

    public void Update(Game? game)
    {
        ActiveGameState? next = game is null
            ? null
            : new ActiveGameState(
                game.SerializedGameName,
                game.Name,
                game.InstallFolderPath,
                game.ProzessName,
                game.GameImage,
                game.LivelyWallpaperScreen,
                0);

        long currentRevision;
        lock (stateLock)
        {
            if (HaveSameState(current, next))
            {
                return;
            }

            revision++;
            currentRevision = revision;
            next = next is null ? null : next with { Revision = revision };
            current = next;
        }

        eventBus.Publish(new ActiveGameChangedEvent(next, currentRevision));
    }

    private static bool HaveSameState(ActiveGameState? first, ActiveGameState? second)
    {
        if (first is null || second is null)
        {
            return first is null && second is null;
        }

        return string.Equals(first.InstallFolderPath, second.InstallFolderPath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(first.SerializedGameName, second.SerializedGameName, StringComparison.Ordinal)
            && string.Equals(first.Name, second.Name, StringComparison.Ordinal)
            && string.Equals(first.ProcessName, second.ProcessName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(first.GameImage, second.GameImage, StringComparison.OrdinalIgnoreCase)
            && first.LegacyWallpaperScreen == second.LegacyWallpaperScreen;
    }
}
