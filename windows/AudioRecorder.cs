using NAudio.Wave;

namespace Vocee;

/// <summary>
/// Records the default microphone as 16 kHz mono 16-bit PCM (what whisper
/// wants) and reports a 0..1 level per buffer for the waveform overlay.
/// </summary>
sealed class AudioRecorder
{
    public const int SampleRate = 16000;

    /// <summary>
    /// Peak levels are mapped on a dB scale so normal speech fills the meter
    /// (same as the Mac app).
    /// </summary>
    const float NoiseFloorDb = -50f;

    readonly object gate = new();
    MemoryStream pcm = new();
    WaveInEvent? waveIn;
    TaskCompletionSource? stopped;

    /// <summary>Raised on the capture thread, not the UI thread.</summary>
    public event Action<float>? Level;

    public void Start()
    {
        if (waveIn != null) return;
        lock (gate) pcm = new MemoryStream();

        var w = new WaveInEvent
        {
            DeviceNumber = -1, // WAVE_MAPPER: the default recording device, resampled by Windows
            WaveFormat = new WaveFormat(SampleRate, 16, 1),
            BufferMilliseconds = 50,
        };
        w.DataAvailable += OnDataAvailable;
        w.RecordingStopped += OnRecordingStopped;
        try
        {
            w.StartRecording();
        }
        catch
        {
            w.Dispose();
            throw;
        }
        waveIn = w;
    }

    /// <summary>Stops recording and returns the raw PCM captured so far.</summary>
    public async Task<byte[]> StopAsync()
    {
        var w = waveIn;
        if (w == null) return [];
        waveIn = null;

        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        stopped = tcs;
        w.StopRecording();
        // RecordingStopped fires after the last buffer has been delivered.
        await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(2)));
        w.Dispose();

        lock (gate) return pcm.ToArray();
    }

    /// <summary>Stops without waiting for or returning the audio (used on quit).</summary>
    public void Abort()
    {
        var w = waveIn;
        waveIn = null;
        w?.Dispose();
    }

    void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (gate) pcm.Write(e.Buffer, 0, e.BytesRecorded);

        int peak = 0;
        for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
        {
            int sample = Math.Abs((int)BitConverter.ToInt16(e.Buffer, i));
            if (sample > peak) peak = sample;
        }
        Level?.Invoke(NormalizedLevel(peak));
    }

    void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null) Log.Write($"recording stopped with error: {e.Exception}");
        stopped?.TrySetResult();
    }

    static float NormalizedLevel(int peak)
    {
        if (peak <= 0) return 0;
        float amplitude = peak / (float)short.MaxValue;
        float db = 20 * MathF.Log10(amplitude);
        return Math.Clamp((db - NoiseFloorDb) / (0 - NoiseFloorDb), 0, 1);
    }

    public static byte[] EncodeWav(byte[] pcm)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        const short blockAlign = channels * (bitsPerSample / 8);

        using var ms = new MemoryStream(44 + pcm.Length);
        using (var w = new BinaryWriter(ms))
        {
            w.Write("RIFF"u8);
            w.Write(36 + pcm.Length);
            w.Write("WAVE"u8);
            w.Write("fmt "u8);
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write(channels);
            w.Write(SampleRate);
            w.Write(SampleRate * blockAlign); // byte rate
            w.Write(blockAlign);
            w.Write(bitsPerSample);
            w.Write("data"u8);
            w.Write(pcm.Length);
            w.Write(pcm);
        }
        return ms.ToArray();
    }
}
