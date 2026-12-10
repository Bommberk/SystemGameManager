namespace SystemGameManager.AudioManager.Service;

using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

public sealed class ProcessAudioService
{
    public const string DEFAULT_MUSIC_APP_NAME = "Spotify";

    private readonly int processId;
    private readonly SystemAudioService systemAudioService = new();

    public ProcessAudioService(Process process)
    {
        ArgumentNullException.ThrowIfNull(process);
        processId = process.Id;
    }

    public int? GetVolumePercent()
    {
        int? activeVolume = null;
        int? highestVolume = null;

        ForEachAudioSession(session =>
        {
            if (session.GetProcessID != (uint)processId)
            {
                return;
            }

            int volume = (int)Math.Round(session.SimpleAudioVolume.Volume * 100f);
            highestVolume = Math.Max(highestVolume ?? 0, volume);
            if (session.State == AudioSessionState.AudioSessionStateActive)
            {
                activeVolume = Math.Max(activeVolume ?? 0, volume);
            }
        });

        return activeVolume ?? highestVolume;
    }

    public float? GetAudioLevel()
    {
        float? highestPeak = null;

        ForEachAudioSession(session =>
        {
            if (session.GetProcessID != (uint)processId
                || session.State != AudioSessionState.AudioSessionStateActive)
            {
                return;
            }

            float peak = session.AudioMeterInformation.MasterPeakValue;
            highestPeak = Math.Max(highestPeak ?? 0, peak);
        });

        return highestPeak;
    }

    public string GetAudioSessionDiagnostics()
    {
        var sessionDetails = new List<string>();

        ForEachAudioSession(session =>
        {
            uint sessionProcessId = session.GetProcessID;
            string? processName = systemAudioService.GetProcessName(sessionProcessId);
            bool isRelevantProcess = sessionProcessId == (uint)processId
                || string.Equals(processName, DEFAULT_MUSIC_APP_NAME, StringComparison.OrdinalIgnoreCase)
                || processName?.Contains("GTA", StringComparison.OrdinalIgnoreCase) == true;
            if (!isRelevantProcess)
            {
                return;
            }

            float peak = session.AudioMeterInformation.MasterPeakValue;
            float volumePercent = session.SimpleAudioVolume.Volume * 100f;
            sessionDetails.Add(
                $"{processName ?? "Unknown"} PID={sessionProcessId}, state={session.State}, "
                + $"volume={volumePercent:F0}%, peak={peak * 100f:F1}%");
        });

        return sessionDetails.Count == 0
            ? "no matching GTA/Spotify sessions"
            : string.Join(" | ", sessionDetails);
    }

    public bool SetVolumePercent(int volumePercent)
    {
        if (volumePercent is < 0 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(volumePercent), "The percentage must be between 0 and 100.");
        }

        bool foundSession = false;
        ForEachAudioSession(session =>
        {
            if (session.GetProcessID != (uint)processId)
            {
                return;
            }

            session.SimpleAudioVolume.Volume = volumePercent / 100f;
            foundSession = true;
        });

        return foundSession;
    }

    public static int? GetMusicAppVolume(string musicAppName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(musicAppName);

        var systemAudioService = new SystemAudioService();
        int? activeVolume = null;
        int? highestVolume = null;

        ForEachAudioSession(session =>
        {
            var processName = systemAudioService.GetProcessName(session.GetProcessID);
            if (string.IsNullOrWhiteSpace(processName)
                || !processName.Equals(musicAppName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            int volume = (int)Math.Round(session.SimpleAudioVolume.Volume * 100f);
            highestVolume = Math.Max(highestVolume ?? 0, volume);
            if (session.State == AudioSessionState.AudioSessionStateActive)
            {
                activeVolume = Math.Max(activeVolume ?? 0, volume);
            }
        });

        return activeVolume ?? highestVolume;
    }

    private static void ForEachAudioSession(Action<AudioSessionControl> action)
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);

        for (int deviceIndex = 0; deviceIndex < devices.Count; deviceIndex++)
        {
            using var device = devices[deviceIndex];
            var sessions = device.AudioSessionManager.Sessions;

            for (int sessionIndex = 0; sessionIndex < sessions.Count; sessionIndex++)
            {
                using var session = sessions[sessionIndex];
                action(session);
            }
        }
    }
}
