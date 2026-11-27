using System.Runtime.Versioning;
using NAudio.Wave;

namespace SpeechApp.Services;

/// <summary>Windows'ta NAudio (WaveInEvent) ile mikrofondan 16 kHz mono kayıt.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsAudioRecorder : IAudioRecorder
{
    private readonly PcmBuffer _pcm = new();
    private WaveInEvent? _waveIn;

    public bool IsRecording => _waveIn is not null;

    public event Action<double>? LevelChanged;

    public void Start()
    {
        if (_waveIn is not null)
            throw new SpeechException("Kayıt zaten devam ediyor.");
        if (WaveInEvent.DeviceCount == 0)
            throw new SpeechException("Bilgisayarda kullanılabilir bir mikrofon bulunamadı.");

        _pcm.TakeAll();
        var waveIn = new WaveInEvent
        {
            WaveFormat = new WaveFormat(IAudioRecorder.SampleRate, 16, 1),
            BufferMilliseconds = 100
        };
        waveIn.DataAvailable += (_, e) => LevelChanged?.Invoke(_pcm.Append(e.Buffer, e.BytesRecorded));

        try
        {
            waveIn.StartRecording();
        }
        catch (Exception ex)
        {
            waveIn.Dispose();
            throw new SpeechException($"Mikrofon açılamadı: {ex.Message}", ex);
        }

        _waveIn = waveIn;
    }

    public RecordedAudio Stop()
    {
        if (_waveIn is not null)
        {
            _waveIn.StopRecording();
            _waveIn.Dispose();
            _waveIn = null;
        }
        return _pcm.TakeAll();
    }

    public void Dispose() => Stop();
}
