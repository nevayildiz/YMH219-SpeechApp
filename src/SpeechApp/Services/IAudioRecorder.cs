namespace SpeechApp.Services;

/// <summary>
/// Mikrofondan 16 kHz, 16 bit, mono PCM ses kaydeder (Whisper'ın beklediği biçim).
/// </summary>
public interface IAudioRecorder : IDisposable
{
    const int SampleRate = 16000;

    bool IsRecording { get; }

    /// <summary>Anlık ses seviyesi (0–1). Arka plan iş parçacığından tetiklenir.</summary>
    event Action<double>? LevelChanged;

    /// <summary>Kaydı başlatır; mikrofon yoksa/açılamazsa <see cref="SpeechException"/> fırlatır.</summary>
    void Start();

    /// <summary>Kaydı durdurur ve kaydedilen ham PCM verisini döner.</summary>
    RecordedAudio Stop();
}

/// <summary>Kaydedilen ham ses ve kaydın en yüksek seviyesi (sessizlik/izin kontrolü için).</summary>
public sealed record RecordedAudio(byte[] Pcm16, double PeakLevel)
{
    public TimeSpan Duration =>
        TimeSpan.FromSeconds(Pcm16.Length / 2.0 / IAudioRecorder.SampleRate);
}
