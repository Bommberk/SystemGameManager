namespace SystemGameManager.Games.Entity;

using SystemGameManager.Games.Service;
using System.Reflection;

public class Game
{
    public const int MUSIC_VOLUME_PERCENT = 50;
    public const int GAME_VOLUME_PERCENT = 100;
    public const string TABLE_NAME = "Game";
    public static Game[]? InstalledGames { get; set; }
    public string Name { get; set; }
    public string SerializedGameName { get; set; }
    public string InstallFolderPath { get; set; }
    public string ExePath { get; set; }
    public string ProzessName { get; set; } 
    public int? MusicVolumePercent { get; set; } = MUSIC_VOLUME_PERCENT;
    public int? GameVolumePercent { get; set; } = GAME_VOLUME_PERCENT;
    public string? AudioOutputDevice { get; set; }
    public string? GameImage { get; set; }
    public bool IsRemovedFromView { get; set; } = false;
    public int? LivelyWallpaperScreen { get; set; }

    public Game(string name, string serializedGameName, string installFolderPath, string exePath, string prozessName = "nothing found", int? musicVolumePercent = null, int? gameVolumePercent = null, string? audioOutputDevice = null, string? gameImage = null, bool isRemovedFromView = false, int? livelyWallpaperScreen = null)
    {
        Name = name;
        SerializedGameName = serializedGameName;
        InstallFolderPath = installFolderPath;
        ExePath = exePath;
        ProzessName = prozessName;
        MusicVolumePercent = musicVolumePercent;
        GameVolumePercent = gameVolumePercent;
        AudioOutputDevice = audioOutputDevice;
        GameImage = gameImage;
        IsRemovedFromView = isRemovedFromView;
        LivelyWallpaperScreen = livelyWallpaperScreen;
    }

    public static void WriteGamesFromDatabase()
    {
        var databaseController = new DatabaseController();
        // databaseController.ShowTable(TABLE_NAME);
    }

    public static void SaveGames(Game[]? games = null)
    {
        var databaseController = new DatabaseController();
        databaseController.GetDatabaseService().RecordManager(games ?? InstalledGames, removeMissing: false);
    }
    public static void UpdateMultibleGames(Game[] games)
    {
        foreach (var game in games)
        {
            UpdateGame(game);
        }
    }
    public static void UpdateGame(Game game)
    {
        var databaseController = new DatabaseController();
        databaseController.GetDatabaseService().UpdateRecordByName(TABLE_NAME, game.Name, game);

        var installedGame = InstalledGames?.FirstOrDefault(
            installedGame => string.Equals(installedGame.Name, game.Name, StringComparison.OrdinalIgnoreCase));
        if (installedGame is not null && !ReferenceEquals(installedGame, game))
        {
            installedGame.MusicVolumePercent = game.MusicVolumePercent;
            installedGame.GameVolumePercent = game.GameVolumePercent;
            installedGame.AudioOutputDevice = game.AudioOutputDevice;
            installedGame.GameImage = game.GameImage;
            installedGame.IsRemovedFromView = game.IsRemovedFromView;
            installedGame.LivelyWallpaperScreen = game.LivelyWallpaperScreen;
        }
    }
    public static Game[] GetGames()
    {
        var installedPaths = new HashSet<string>(
            (InstalledGames ?? Array.Empty<Game>()).Select(game => game.InstallFolderPath),
            StringComparer.OrdinalIgnoreCase);
        return GetSavedGames().Where(game => installedPaths.Contains(game.InstallFolderPath)).ToArray();
    }

    public static Game[] GetSavedGames()
    {
        var databaseController = new DatabaseController();
        var games = databaseController.GetDatabaseService().GetTableRecords<Game>(TABLE_NAME);
        return games ?? Array.Empty<Game>();
    }
}   