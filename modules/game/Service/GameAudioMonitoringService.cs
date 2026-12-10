namespace SystemGameManager.Games.Service;

using System.Threading;
using SystemGameManager.AudioManager.Controller;
using SystemGameManager.AudioManager.Entity;
using SystemGameManager.AudioManager.Service;
using SystemGameManager.Games.Entity;
using SystemGameManager.Handler;

class GameAudioMonitoringService
: GameAudioService, IDisposable
{
    private const int AUDIO_CHECK_INTERVAL_MS = 2000;

    private System.Threading.Timer? audioMonitorTimer;
    private int isCheckingAudio;
    private int isMonitoringTick;
    private string? lastAppliedGamePath;
    private int? lastAppliedMusicVolume;
    private int? previousMusicAppVolume;
    private bool isGameMusicOverrideActive;
    private string? previousAudioOutputDeviceId;
    private string? lastAppliedAudioOutputDeviceId;
    private readonly DynamicAudioService dynamicAudioService = new();
    private readonly AudioManagerController audioManagerController = new();
    private readonly ActiveGameStateService activeGameState;

    public GameAudioMonitoringService(ActiveGameStateService activeGameState)
    {
        this.activeGameState = activeGameState ?? throw new ArgumentNullException(nameof(activeGameState));
    }

    /// <summary>
    /// true, sobald im Audio des aktuell laufenden Spiels Sprache erkannt wird. Läuft pro Spiel,
    /// da immer nur das gerade aktive (im Vordergrund laufende) Spiel überwacht wird.
    /// </summary>
    public bool IsCurrentlySpeech => audioManagerController.IsCurrentlySpeech;

    public void StartAudioMonitoring(int intervalMs = AUDIO_CHECK_INTERVAL_MS)
    {
        int effectiveInterval = Math.Max(500, intervalMs);

        audioMonitorTimer?.Dispose();
        audioMonitorTimer = new System.Threading.Timer(_ =>
        {
            if (Interlocked.Exchange(ref isMonitoringTick, 1) == 1)
            {
                return;
            }

            try
            {
                // Einmal pro Tick ermitteln, welches Spiel gerade aktiv ist, damit Lautstärke-Anpassung
                // und Aufnahme-/Sprecherkennungs-Überwachung konsistent für dasselbe Spiel laufen
                // (kein hartkodiertes Programm, sondern immer das aktuell aktive Spiel).
                Game? runningGame = GetGameProcess.GetRunningOpenGame(out int? runningProcessId);
                activeGameState.Update(runningGame);

                bool hasActiveHotkeyOverride = AudioOverrideRegistry.HasActiveOverride;
                bool isDynamicAudioEnabled = dynamicAudioService.IsEnabled;
                if (runningGame is not null && (!hasActiveHotkeyOverride || isDynamicAudioEnabled))
                {
                    SetAudioWhenGameStarts(
                        runningGame,
                        dynamicAudioEnabled: isDynamicAudioEnabled,
                        applyMusicVolume: !hasActiveHotkeyOverride);
                }

                dynamicAudioService.UpdateActiveGame(runningGame, runningProcessId, hasActiveHotkeyOverride);

                if (runningGame is null && !hasActiveHotkeyOverride)
                {
                    SetAudioWhenGameStarts(null);
                }

                audioManagerController.StartCaptureMonitoring(runningGame?.ProzessName);
            }
            catch (Exception exception)
            {
                ErrorHandler.Handle(exception, ErrorSeverity.Warning, showDialog: false);
            }
            finally
            {
                Interlocked.Exchange(ref isMonitoringTick, 0);
            }
        }, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(effectiveInterval));
    }

    public void UpdateDynamicAudioSettings(DynamicAudioSettings settings)
    {
        dynamicAudioService.UpdateSettings(settings);
    }

    public void SetAudioWhenGameStarts(
        Game? runningGame = null,
        bool dynamicAudioEnabled = false,
        bool applyMusicVolume = true)
    {
        if (Interlocked.Exchange(ref isCheckingAudio, 1) == 1)
        {
            return;
        }

        try
        {
            runningGame ??= GetGameProcess.GetRunningOpenGame();
            int? currentMusicAppVolume = ProcessAudioService.GetMusicAppVolume(DEFAULT_MUSIC_APP_NAME);

            if (runningGame is not null)
            {
                if (!isGameMusicOverrideActive)
                {
                    previousMusicAppVolume = currentMusicAppVolume;
                    previousAudioOutputDeviceId = systemAudioService.GetDefaultAudioOutputDeviceId();
                    isGameMusicOverrideActive = true;
                    mlog($"Merke vorherige Musiklautstärke: {previousMusicAppVolume ?? Game.MUSIC_VOLUME_PERCENT}%");
                }

                string? currentGamePath = runningGame.InstallFolderPath;
                int targetMusicVolume = runningGame.MusicVolumePercent ?? Game.MUSIC_VOLUME_PERCENT;

                string? targetAudioOutputDeviceId = null;
                if (!string.IsNullOrWhiteSpace(runningGame.AudioOutputDevice))
                {
                    targetAudioOutputDeviceId = systemAudioService.GetAudioOutputDeviceIdByName(runningGame.AudioOutputDevice);
                }

                bool audioOutputChanged = !string.IsNullOrWhiteSpace(targetAudioOutputDeviceId)
                    && !string.Equals(lastAppliedAudioOutputDeviceId, targetAudioOutputDeviceId, StringComparison.OrdinalIgnoreCase);

                bool gameOrTargetChanged = !string.Equals(lastAppliedGamePath, currentGamePath, StringComparison.OrdinalIgnoreCase)
                    || lastAppliedMusicVolume != targetMusicVolume;
                bool musicNeedsUpdate = applyMusicVolume
                    && (gameOrTargetChanged || (!dynamicAudioEnabled && currentMusicAppVolume != targetMusicVolume));

                if (!gameOrTargetChanged && !musicNeedsUpdate && !audioOutputChanged)
                {
                    return;
                }

                if (musicNeedsUpdate)
                {
                    SetAudio(musicVolume: targetMusicVolume);
                }

                if (audioOutputChanged && !string.IsNullOrWhiteSpace(targetAudioOutputDeviceId))
                {
                    mlog($"Setze Audioausgabe für Spiel '{runningGame.Name}': {runningGame.AudioOutputDevice}");
                    systemAudioService.SetDefaultAudioOutputDevice(targetAudioOutputDeviceId);
                    lastAppliedAudioOutputDeviceId = targetAudioOutputDeviceId;
                }

                lastAppliedGamePath = currentGamePath;
                lastAppliedMusicVolume = targetMusicVolume;
                return;
            }

            if (!isGameMusicOverrideActive)
            {
                return;
            }

            int restoreMusicVolume = previousMusicAppVolume ?? Game.MUSIC_VOLUME_PERCENT;
            mlog($"Kein Spiel mehr offen. Musiklautstärke wird auf {restoreMusicVolume}% zurückgesetzt.");
            SetAudio(musicVolume: restoreMusicVolume);

            if (!string.IsNullOrWhiteSpace(previousAudioOutputDeviceId) && !string.IsNullOrWhiteSpace(lastAppliedAudioOutputDeviceId))
            {
                mlog($"Stelle Audioausgabe auf vorheriges Gerät zurück.");
                systemAudioService.SetDefaultAudioOutputDevice(previousAudioOutputDeviceId);
            }

            lastAppliedGamePath = null;
            lastAppliedMusicVolume = restoreMusicVolume;
            lastAppliedAudioOutputDeviceId = null;
            previousMusicAppVolume = null;
            previousAudioOutputDeviceId = null;
            isGameMusicOverrideActive = false;
        }
        finally
        {
            Interlocked.Exchange(ref isCheckingAudio, 0);
        }
    }

    public void StopAudioMonitoring()
    {
        audioMonitorTimer?.Dispose();
        audioMonitorTimer = null;
    }

    public void Dispose()
    {
        StopAudioMonitoring();
        dynamicAudioService.Dispose();
        audioManagerController.Dispose();
    }
}