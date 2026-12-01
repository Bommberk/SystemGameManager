namespace SystemGameManager.Games.Service;

public sealed record ActiveGameState(
    string SerializedGameName,
    string Name,
    string InstallFolderPath,
    string ProcessName,
    string? GameImage,
    int? LegacyWallpaperScreen,
    long Revision);

public sealed record ActiveGameStateSnapshot(ActiveGameState? Current, long Revision);

public interface IActiveGameStateSource
{
    ActiveGameStateSnapshot Snapshot { get; }
}
