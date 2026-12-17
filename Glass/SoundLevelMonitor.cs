using NAudio;
using NAudio.Wave;

namespace Glass;

internal sealed class SoundLevelMonitor : IDisposable
{
    private WaveIn? _waveIn;
    private double _thresholdPercent = 45;
    private long _lastLevelUpdate;
    private long _lastLoudSound;

    public event Action<double>? LevelChanged;
    public event Action? LoudSoundDetected;
    public event Action<string>? CaptureFailed;

    public bool IsRunning => _waveIn is not null;

    public void SetThresholdPercent(double thresholdPercent)
    {
        _thresholdPercent = Math.Clamp(thresholdPercent, 5, 100);
    }

    public void Start()
    {
        if (IsRunning)
        {
            return;
        }

        if (WaveIn.DeviceCount == 0)
        {
            throw new InvalidOperationException("No microphone input device is available.");
        }

        var waveIn = new WaveIn
        {
            DeviceNumber = 0,
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 100,
            NumberOfBuffers = 3
        };
        waveIn.DataAvailable += WaveIn_DataAvailable;
        waveIn.RecordingStopped += WaveIn_RecordingStopped;
        _waveIn = waveIn;

        try
        {
            waveIn.StartRecording();
        }
        catch (Exception exception) when (exception is MmException or InvalidOperationException)
        {
            _waveIn = null;
            waveIn.Dispose();
            throw;
        }
    }

    public void Stop()
    {
        var waveIn = Interlocked.Exchange(ref _waveIn, null);
        if (waveIn is null)
        {
            return;
        }

        waveIn.DataAvailable -= WaveIn_DataAvailable;
        waveIn.RecordingStopped -= WaveIn_RecordingStopped;
        try
        {
            waveIn.StopRecording();
        }
        finally
        {
            waveIn.Dispose();
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private void WaveIn_DataAvailable(object? sender, WaveInEventArgs e)
    {
        var peak = 0;
        for (var index = 0; index + 1 < e.BytesRecorded; index += 2)
        {
            var sample = (short)(e.Buffer[index] | e.Buffer[index + 1] << 8);
            peak = Math.Max(peak, Math.Abs((int)sample));
        }

        var peakPercent = peak * 100.0 / short.MaxValue;
        var now = Environment.TickCount64;
        if (now - _lastLevelUpdate >= 100)
        {
            _lastLevelUpdate = now;
            LevelChanged?.Invoke(peakPercent);
        }

        if (peakPercent >= _thresholdPercent && now - _lastLoudSound >= 1200)
        {
            _lastLoudSound = now;
            LoudSoundDetected?.Invoke();
        }
    }

    private void WaveIn_RecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            CaptureFailed?.Invoke(e.Exception.Message);
        }
    }
}
