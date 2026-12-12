namespace SystemGameManager.AudioManager.Service;

using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;
using SystemGameManager.Handler;

public sealed class ProcessAudioService
    : IDisposable
{
    public const string DEFAULT_MUSIC_APP_NAME = "Spotify";
    private const int AUDIO_CAPTURE_BUFFER_LENGTH_MS = 20;
    private static readonly long AUDIO_LEVEL_STALE_AFTER_TICKS = Stopwatch.Frequency / 10;

    private readonly int processId;
    private readonly object captureLock = new();
    private readonly SystemAudioService systemAudioService = new();
    private WasapiRecorder? audioLevelRecorder;
    private int latestPeakBits;
    private long lastAudioPacketTimestamp;
    private bool isDisposed;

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

    public async Task StartAudioLevelCaptureAsync()
    {
        lock (captureLock)
        {
            ObjectDisposedException.ThrowIf(isDisposed, this);
            if (audioLevelRecorder is not null)
            {
                throw new InvalidOperationException("Process audio capture is already running.");
            }
        }

        var recorder = await new WasapiRecorderBuilder()
            .WithProcessLoopback((uint)processId, ProcessLoopbackMode.IncludeTargetProcessTree)
            .WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(44100, 2))
            .WithBufferLength(AUDIO_CAPTURE_BUFFER_LENGTH_MS)
            .BuildAsync()
            .ConfigureAwait(false);

        try
        {
            lock (captureLock)
            {
                if (isDisposed)
                {
                    recorder.Dispose();
                    return;
                }

                audioLevelRecorder = recorder;
                recorder.DataAvailable += OnAudioDataAvailable;
                recorder.RecordingStopped += OnRecordingStopped;
                recorder.StartRecording();
            }
        }
        catch
        {
            lock (captureLock)
            {
                if (ReferenceEquals(audioLevelRecorder, recorder))
                {
                    audioLevelRecorder = null;
                }

                recorder.DataAvailable -= OnAudioDataAvailable;
                recorder.RecordingStopped -= OnRecordingStopped;
            }

            recorder.Dispose();
            throw;
        }
    }

    public float GetAudioLevelDbfs()
    {
        long lastPacketTimestamp = Interlocked.Read(ref lastAudioPacketTimestamp);
        if (lastPacketTimestamp == 0
            || Stopwatch.GetTimestamp() - lastPacketTimestamp > AUDIO_LEVEL_STALE_AFTER_TICKS)
        {
            return -60f;
        }

        float peak = BitConverter.Int32BitsToSingle(Volatile.Read(ref latestPeakBits));
        if (!float.IsFinite(peak) || peak <= 0f)
        {
            return -60f;
        }

        return (float)Math.Clamp(20d * Math.Log10(peak), -60d, 0d);
    }

    private void OnAudioDataAvailable(
        ReadOnlySpan<byte> buffer,
        AudioClientBufferFlags flags,
        long devicePosition,
        long qpcPosition)
    {
        float peak = 0f;
        if ((flags & AudioClientBufferFlags.Silent) == 0)
        {
            ReadOnlySpan<float> samples = MemoryMarshal.Cast<byte, float>(buffer);
            foreach (float sample in samples)
            {
                if (float.IsFinite(sample))
                {
                    peak = Math.Max(peak, Math.Abs(sample));
                }
            }
        }

        Interlocked.Exchange(ref latestPeakBits, BitConverter.SingleToInt32Bits(peak));
        Interlocked.Exchange(ref lastAudioPacketTimestamp, Stopwatch.GetTimestamp());
    }

    private static void OnRecordingStopped(object? sender, StoppedEventArgs eventArgs)
    {
        if (eventArgs.Exception is not null)
        {
            ErrorHandler.Handle(eventArgs.Exception, ErrorSeverity.Warning, showDialog: false);
        }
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

    public void Dispose()
    {
        lock (captureLock)
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;
            if (audioLevelRecorder is null)
            {
                return;
            }

            audioLevelRecorder.DataAvailable -= OnAudioDataAvailable;
            audioLevelRecorder.RecordingStopped -= OnRecordingStopped;
            audioLevelRecorder.StopRecording();
            audioLevelRecorder.Dispose();
            audioLevelRecorder = null;
        }
    }
}
