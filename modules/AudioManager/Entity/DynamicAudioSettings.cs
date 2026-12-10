namespace SystemGameManager.AudioManager.Entity;

using System.ComponentModel.DataAnnotations;
using SystemGameManager.Database.Controller;

public sealed class DynamicAudioSettings
{
    public const string TABLE_NAME = "DynamicAudioSettings";

    [Key]
    public Guid SettingsId { get; set; } = Guid.NewGuid();
    public bool IsEnabled { get; set; }
    public int LoudGameMusicPercent { get; set; } = 30;
    public int QuietGameMusicPercent { get; set; } = 100;
    public int QuietGameLevelPercent { get; set; } = 5;
    public int LoudGameLevelPercent { get; set; } = 60;

    public static DynamicAudioSettings GetSettings()
    {
        var databaseService = new DatabaseController().GetDatabaseService();
        var settings = databaseService.GetTableRecords<DynamicAudioSettings>(TABLE_NAME)?.FirstOrDefault();
        if (settings is not null)
        {
            return settings;
        }

        settings = new DynamicAudioSettings();
        databaseService.RecordManager(settings);
        return settings;
    }

    public static DynamicAudioSettings UpdateSettings(
        bool isEnabled,
        int loudGameMusicPercent,
        int quietGameMusicPercent,
        int quietGameLevelPercent,
        int loudGameLevelPercent)
    {
        ValidatePercent(loudGameMusicPercent, nameof(loudGameMusicPercent));
        ValidatePercent(quietGameMusicPercent, nameof(quietGameMusicPercent));
        ValidatePercent(quietGameLevelPercent, nameof(quietGameLevelPercent));
        ValidatePercent(loudGameLevelPercent, nameof(loudGameLevelPercent));
        ValidateGameLevelRange(quietGameLevelPercent, loudGameLevelPercent);

        var databaseService = new DatabaseController().GetDatabaseService();
        var settings = databaseService.GetTableRecords<DynamicAudioSettings>(TABLE_NAME)?.FirstOrDefault()
            ?? new DynamicAudioSettings();

        settings.IsEnabled = isEnabled;
        settings.LoudGameMusicPercent = loudGameMusicPercent;
        settings.QuietGameMusicPercent = quietGameMusicPercent;
        settings.QuietGameLevelPercent = quietGameLevelPercent;
        settings.LoudGameLevelPercent = loudGameLevelPercent;
        databaseService.RecordManager(settings);
        return settings;
    }

    private static void ValidateGameLevelRange(int quietGameLevelPercent, int loudGameLevelPercent)
    {
        if (loudGameLevelPercent <= quietGameLevelPercent)
        {
            throw new ArgumentOutOfRangeException(
                nameof(loudGameLevelPercent),
                "The loud game level must be higher than the quiet game level.");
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
