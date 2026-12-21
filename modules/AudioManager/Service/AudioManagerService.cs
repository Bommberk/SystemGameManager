namespace SystemGameManager.AudioManager.Service;

using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

class AudioManagerService
{
    public bool IsProgramPlayingAudio(string programName)
    {
        Process[] processes = Process.GetProcessesByName(programName);
        if(processes.Length == 0)
            return false;

        using MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
        MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);

        // Windows/NAudio erlauben kein direktes Capture einzelner Prozesse, deshalb wird nur geprüft ob eine der Prozessinstanzen gerade aktiv Audio abspielt
        SessionCollection sessions = device.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++)
        {
            AudioSessionControl session = sessions[i];
            uint sessionProcessId = session.GetProcessID;

            bool matchesProcess = false;
            foreach (Process process in processes)
            {
                if (sessionProcessId == (uint)process.Id)
                {
                    matchesProcess = true;
                    break;
                }
            }

            if (matchesProcess && session.State == AudioSessionState.AudioSessionStateActive)
            {
                return true;
            }
        }

        return false;
    }

    public WasapiRecorder CreateSystemLoopbackCapture()
    {
        MMDeviceEnumerator enumerator = new MMDeviceEnumerator();
        MMDevice device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        return new WasapiRecorderBuilder()
            .WithDevice(device)
            .WithLoopbackCapture()
            .Build();
    }

    public void SaveWavAudioFileFromCapture(WasapiRecorder capture, string filePath)
    {
        if(capture == null)
            throw new ArgumentNullException(nameof(capture));

        // WaveFileWriter darf erst nach RecordingStopped disposed werden, sonst wird die .wav vor dem Schreiben der Audiodaten finalisiert
        WaveFileWriter writer = new WaveFileWriter(filePath, capture.WaveFormat);
        capture.DataAvailable += (buffer, flags, devicePosition, qpcPosition) =>
        {
            byte[] audioData = buffer.ToArray();
            writer.Write(audioData, 0, audioData.Length);
        };
        capture.RecordingStopped += (s, e) =>
        {
            writer.Dispose();
            capture.Dispose();
        };
        capture.StartRecording();
    }
}