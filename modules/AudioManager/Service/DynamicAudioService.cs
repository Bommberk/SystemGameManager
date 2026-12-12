namespace SystemGameManager.AudioManager.Service;

using System.Diagnostics;
using System.Threading;
using SystemGameManager.AudioManager.Entity;
using SystemGameManager.Games.Entity;
using SystemGameManager.Handler;

public sealed class DynamicAudioService : IDisposable
{
    private const int AUDIO_CHECK_INTERVAL_MS = 20;
    private const float GAME_LEVEL_SMOOTHING_FACTOR = 0.35f;

    private readonly object stateLock = new();
    private readonly SystemAudioService systemAudioService = new();
    private DynamicAudioSettings settings = DynamicAudioSettings.GetSettings();
    private System.Threading.Timer? audioMonitorTimer;
    private ProcessAudioService? processAudioService;
    private Game? activeGame;
    private int? activeProcessId;
    private int? baseMusicVolumePercent;
    private int? lastAppliedMusicVolumePercent;
    private int? lastKnownGameMusicVolumePercent;
    private float? smoothedGameAudioLevelDbfs;
    private bool hasHotkeyOverride;
    private int isMonitoringTick;
    private long lastDiagnosticLogTimestamp;

    public bool IsEnabled
    {
        get
        {
            lock (stateLock)
            {
                return settings.IsEnabled;
            }
        }
    }

    public void UpdateSettings(DynamicAudioSettings updatedSettings)
    {
        ArgumentNullException.ThrowIfNull(updatedSettings);
        ValidatePercent(updatedSettings.LoudGameMusicPercent, nameof(updatedSettings.LoudGameMusicPercent));
        ValidatePercent(updatedSettings.QuietGameMusicPercent, nameof(updatedSettings.QuietGameMusicPercent));
        ValidateGameLevelDbfs(updatedSettings.QuietGameLevelDbfs, nameof(updatedSettings.QuietGameLevelDbfs));
        ValidateGameLevelDbfs(updatedSettings.LoudGameLevelDbfs, nameof(updatedSettings.LoudGameLevelDbfs));
        if (updatedSettings.LoudGameLevelDbfs <= updatedSettings.QuietGameLevelDbfs)
        {
            throw new ArgumentOutOfRangeException(
                nameof(updatedSettings.LoudGameLevelDbfs),
                "The loud game level must be closer to 0 dBFS than the quiet game level.");
        }

        lock (stateLock)
        {
            bool wasEnabled = settings.IsEnabled;
            settings = new DynamicAudioSettings
            {
                SettingsId = updatedSettings.SettingsId,
                IsEnabled = updatedSettings.IsEnabled,
                LoudGameMusicPercent = updatedSettings.LoudGameMusicPercent,
                QuietGameMusicPercent = updatedSettings.QuietGameMusicPercent,
                QuietGameLevelDbfs = updatedSettings.QuietGameLevelDbfs,
                LoudGameLevelDbfs = updatedSettings.LoudGameLevelDbfs
            };

            if (!settings.IsEnabled)
            {
                StopMonitoringLocked(restoreBaseVolume: true);
                return;
            }

            if (!wasEnabled && activeGame is not null)
            {
                baseMusicVolumePercent = ProcessAudioService.GetMusicAppVolume(ProcessAudioService.DEFAULT_MUSIC_APP_NAME)
                    ?? activeGame.MusicVolumePercent
                    ?? Game.MUSIC_VOLUME_PERCENT;
                lastAppliedMusicVolumePercent = null;
            }

            EnsureMonitoringLocked();
        }
    }

    public void UpdateActiveGame(Game? game, int? processId, bool hasActiveHotkeyOverride)
    {
        lock (stateLock)
        {
            if (game is null || processId is null)
            {
                StopMonitoringLocked(restoreBaseVolume: hasActiveHotkeyOverride);
                activeGame = null;
                activeProcessId = null;
                lastKnownGameMusicVolumePercent = null;
                hasHotkeyOverride = hasActiveHotkeyOverride;
                return;
            }

            int gameMusicVolumePercent = game.MusicVolumePercent ?? Game.MUSIC_VOLUME_PERCENT;
            bool processChanged = activeProcessId != processId
                || !string.Equals(activeGame?.InstallFolderPath, game.InstallFolderPath, StringComparison.OrdinalIgnoreCase);

            if (processChanged)
            {
                StopMonitoringLocked(restoreBaseVolume: false);
                activeGame = game;
                activeProcessId = processId;
                lastKnownGameMusicVolumePercent = gameMusicVolumePercent;
                hasHotkeyOverride = hasActiveHotkeyOverride;
                baseMusicVolumePercent = hasActiveHotkeyOverride
                    ? ProcessAudioService.GetMusicAppVolume(ProcessAudioService.DEFAULT_MUSIC_APP_NAME) ?? gameMusicVolumePercent
                    : gameMusicVolumePercent;
            }
            else
            {
                activeGame = game;

                if (hasActiveHotkeyOverride && !hasHotkeyOverride)
                {
                    baseMusicVolumePercent = ProcessAudioService.GetMusicAppVolume(ProcessAudioService.DEFAULT_MUSIC_APP_NAME)
                        ?? gameMusicVolumePercent;
                    lastAppliedMusicVolumePercent = null;
                }
                else if (!hasActiveHotkeyOverride
                    && (hasHotkeyOverride || lastKnownGameMusicVolumePercent != gameMusicVolumePercent))
                {
                    baseMusicVolumePercent = gameMusicVolumePercent;
                    lastAppliedMusicVolumePercent = null;
                }

                lastKnownGameMusicVolumePercent = gameMusicVolumePercent;
                hasHotkeyOverride = hasActiveHotkeyOverride;
            }

            EnsureMonitoringLocked();
        }
    }

    private void EnsureMonitoringLocked()
    {
        if (!settings.IsEnabled || activeGame is null || activeProcessId is null)
        {
            return;
        }

        if (processAudioService is null)
        {
            try
            {
                using var process = Process.GetProcessById(activeProcessId.Value);
                processAudioService = new ProcessAudioService(process);
                _ = StartProcessAudioCaptureAsync(processAudioService);
            }
            catch (ArgumentException exception)
            {
                ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
                return;
            }
        }

        if (audioMonitorTimer is null)
        {
            audioMonitorTimer = new System.Threading.Timer(
                _ => MonitorAudio(),
                null,
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(AUDIO_CHECK_INTERVAL_MS));
        }
    }

    private async Task StartProcessAudioCaptureAsync(ProcessAudioService audioService)
    {
        try
        {
            await audioService.StartAudioLevelCaptureAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
            lock (stateLock)
            {
                if (ReferenceEquals(processAudioService, audioService))
                {
                    audioService.Dispose();
                    processAudioService = null;
                }
            }
        }
    }

    private void MonitorAudio()
    {
        if (Interlocked.Exchange(ref isMonitoringTick, 1) == 1)
        {
            return;
        }

        try
        {
            lock (stateLock)
            {
                if (!settings.IsEnabled || activeGame is null || processAudioService is null)
                {
                    return;
                }

                int? currentMusicVolume = ProcessAudioService.GetMusicAppVolume(ProcessAudioService.DEFAULT_MUSIC_APP_NAME);
                if (currentMusicVolume.HasValue
                    && lastAppliedMusicVolumePercent.HasValue
                    && currentMusicVolume.Value != lastAppliedMusicVolumePercent.Value)
                {
                    baseMusicVolumePercent = currentMusicVolume.Value;
                }

                baseMusicVolumePercent ??= currentMusicVolume
                    ?? activeGame.MusicVolumePercent
                    ?? Game.MUSIC_VOLUME_PERCENT;

                float gameAudioLevelDbfs = processAudioService.GetAudioLevelDbfs();
                smoothedGameAudioLevelDbfs = smoothedGameAudioLevelDbfs is null
                    ? gameAudioLevelDbfs
                    : smoothedGameAudioLevelDbfs.Value
                        + GAME_LEVEL_SMOOTHING_FACTOR * (gameAudioLevelDbfs - smoothedGameAudioLevelDbfs.Value);
                float levelProgress = Math.Clamp(
                    (smoothedGameAudioLevelDbfs.Value - settings.QuietGameLevelDbfs)
                        / (settings.LoudGameLevelDbfs - settings.QuietGameLevelDbfs),
                    0f,
                    1f);
                float musicPercent = settings.QuietGameMusicPercent
                    + levelProgress * (settings.LoudGameMusicPercent - settings.QuietGameMusicPercent);
                int targetMusicVolume = (int)Math.Round(
                    baseMusicVolumePercent.Value * musicPercent / 100d,
                    MidpointRounding.AwayFromZero);

                bool volumeChangeRequested = currentMusicVolume != targetMusicVolume;
                bool? musicSessionFound = null;
                if (volumeChangeRequested)
                {
                    musicSessionFound = systemAudioService.SetMusicAudio(
                        ProcessAudioService.DEFAULT_MUSIC_APP_NAME,
                        targetMusicVolume);
                }

                LogDiagnostic(smoothedGameAudioLevelDbfs.Value, currentMusicVolume, targetMusicVolume, musicSessionFound);
                lastAppliedMusicVolumePercent = targetMusicVolume;
            }
        }
        catch (Exception exception)
        {
            ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
        }
        finally
        {
            Interlocked.Exchange(ref isMonitoringTick, 0);
        }
    }

    private void LogDiagnostic(
        float gameAudioLevelDbfs,
        int? currentMusicVolume,
        int targetMusicVolume,
        bool? musicSessionFound)
    {
        long timestamp = Stopwatch.GetTimestamp();
        if (timestamp - lastDiagnosticLogTimestamp < Stopwatch.Frequency)
        {
            return;
        }

        lastDiagnosticLogTimestamp = timestamp;

        string musicVolume = currentMusicVolume?.ToString() ?? "Spotify session not found";
        string setResult = musicSessionFound switch
        {
            true => "Spotify session found and updated",
            false => "Spotify session not found when setting volume",
            null => "no volume change needed"
        };

        mlog(
            $"Dynamic Audio diagnostic: game PID={activeProcessId}, level={gameAudioLevelDbfs:F1} dBFS, "
            + $"Spotify current={musicVolume}, base={baseMusicVolumePercent}%, "
            + $"target={targetMusicVolume}%, result={setResult}");
    }

    private void StopMonitoringLocked(bool restoreBaseVolume)
    {
        audioMonitorTimer?.Dispose();
        audioMonitorTimer = null;

        if (restoreBaseVolume && baseMusicVolumePercent.HasValue && lastAppliedMusicVolumePercent.HasValue)
        {
            int? currentMusicVolume = ProcessAudioService.GetMusicAppVolume(ProcessAudioService.DEFAULT_MUSIC_APP_NAME);
            if (currentMusicVolume.HasValue && currentMusicVolume.Value != lastAppliedMusicVolumePercent.Value)
            {
                baseMusicVolumePercent = currentMusicVolume.Value;
            }

            if (currentMusicVolume != baseMusicVolumePercent.Value)
            {
                systemAudioService.SetMusicAudio(
                    ProcessAudioService.DEFAULT_MUSIC_APP_NAME,
                    baseMusicVolumePercent.Value);
            }
        }

        processAudioService?.Dispose();
        processAudioService = null;
        baseMusicVolumePercent = null;
        lastAppliedMusicVolumePercent = null;
        smoothedGameAudioLevelDbfs = null;
    }

    private static void ValidatePercent(int value, string parameterName)
    {
        if (value is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(parameterName, "The percentage must be between 0 and 100.");
        }
    }

    private static void ValidateGameLevelDbfs(int value, string parameterName)
    {
        if (value is < -60 or > 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, "The game level must be between -60 and 0 dBFS.");
        }
    }

    public void Dispose()
    {
        lock (stateLock)
        {
            StopMonitoringLocked(restoreBaseVolume: true);
            activeGame = null;
            activeProcessId = null;
        }
    }
}
