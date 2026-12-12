namespace SystemGameManager.AudioManager.Entity;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SystemGameManager.Database.Controller;

public sealed class DynamicAudioSettings
{
    public const string TABLE_NAME = "DynamicAudioSettings";
    private const int CURRENT_GAME_LEVEL_SCALE_VERSION = 1;
    private const int MIN_GAME_LEVEL_DBFS = -60;

    [Key]
    public Guid SettingsId { get; set; } = Guid.NewGuid();
    public bool IsEnabled { get; set; }
    public int LoudGameMusicPercent { get; set; } = 30;
    public int QuietGameMusicPercent { get; set; } = 100;
    public int QuietGameLevelDbfs { get; set; } = -26;
    public int LoudGameLevelDbfs { get; set; } = -4;

    [JsonIgnore]
    public int GameLevelScaleVersion { get; set; }

    [JsonIgnore]
    public int QuietGameLevelPercent { get; set; } = 5;

    [JsonIgnore]
    public int LoudGameLevelPercent { get; set; } = 60;

    public static DynamicAudioSettings GetSettings()
    {
        var databaseService = new DatabaseController().GetDatabaseService();
        var settings = databaseService.GetTableRecords<DynamicAudioSettings>(TABLE_NAME)?.FirstOrDefault();
        if (settings is null)
        {
            settings = new DynamicAudioSettings
            {
                GameLevelScaleVersion = CURRENT_GAME_LEVEL_SCALE_VERSION
            };
            databaseService.RecordManager(settings);
            return settings;
        }

        if (settings.GameLevelScaleVersion < CURRENT_GAME_LEVEL_SCALE_VERSION)
        {
            settings.QuietGameLevelDbfs = ConvertLegacyPercentToDbfs(settings.QuietGameLevelPercent);
            settings.LoudGameLevelDbfs = ConvertLegacyPercentToDbfs(settings.LoudGameLevelPercent);
            ValidateGameLevelRange(settings.QuietGameLevelDbfs, settings.LoudGameLevelDbfs);
            settings.GameLevelScaleVersion = CURRENT_GAME_LEVEL_SCALE_VERSION;
            databaseService.RecordManager(settings);
        }

        return settings;
    }

    public static DynamicAudioSettings UpdateSettings(
        bool isEnabled,
        int loudGameMusicPercent,
        int quietGameMusicPercent,
        int quietGameLevelDbfs,
        int loudGameLevelDbfs)
    {
        ValidatePercent(loudGameMusicPercent, nameof(loudGameMusicPercent));
        ValidatePercent(quietGameMusicPercent, nameof(quietGameMusicPercent));
        ValidateGameLevelDbfs(quietGameLevelDbfs, nameof(quietGameLevelDbfs));
        ValidateGameLevelDbfs(loudGameLevelDbfs, nameof(loudGameLevelDbfs));
        ValidateGameLevelRange(quietGameLevelDbfs, loudGameLevelDbfs);

        var databaseService = new DatabaseController().GetDatabaseService();
        var settings = GetSettings();

        settings.IsEnabled = isEnabled;
        settings.LoudGameMusicPercent = loudGameMusicPercent;
        settings.QuietGameMusicPercent = quietGameMusicPercent;
        settings.QuietGameLevelDbfs = quietGameLevelDbfs;
        settings.LoudGameLevelDbfs = loudGameLevelDbfs;
        settings.GameLevelScaleVersion = CURRENT_GAME_LEVEL_SCALE_VERSION;
        databaseService.RecordManager(settings);
        return settings;
    }

    private static int ConvertLegacyPercentToDbfs(int percent)
    {
        int clampedPercent = Math.Clamp(percent, 0, 100);
        if (clampedPercent == 0)
        {
            return MIN_GAME_LEVEL_DBFS;
        }

        return Math.Clamp(
            (int)Math.Round(20d * Math.Log10(clampedPercent / 100d), MidpointRounding.AwayFromZero),
            MIN_GAME_LEVEL_DBFS,
            0);
    }

    private static void ValidateGameLevelDbfs(int value, string parameterName)
    {
        if (value is < MIN_GAME_LEVEL_DBFS or > 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                $"The game level must be between {MIN_GAME_LEVEL_DBFS} and 0 dBFS.");
        }
    }

    private static void ValidateGameLevelRange(int quietGameLevelDbfs, int loudGameLevelDbfs)
    {
        if (loudGameLevelDbfs <= quietGameLevelDbfs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(loudGameLevelDbfs),
                "The loud game level must be closer to 0 dBFS than the quiet game level.");
        }
    }

    private static void ValidatePercent(int value, string parameterName)
    {
        if (value is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(parameterName, "The percentage must be between 0 and 100.");
        }
    }
}
