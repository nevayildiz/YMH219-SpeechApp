using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using static SpeechApp.Interop.AudioToolbox;

namespace SpeechApp.Services;

/// <summary>macOS'ta AudioQueue ile mikrofondan 16 kHz mono kayıt.</summary>
[SupportedOSPlatform("macos")]
public sealed class MacAudioRecorder : IAudioRecorder
{
    private const int BufferCount = 3;
    private const uint BufferBytes = IAudioRecorder.SampleRate / 10 * 2; // 100 ms

    private readonly PcmBuffer _pcm = new();

    // Yerel koddan çağrılan geri çağırma, çöp toplayıcı tarafından silinmesin diye alanda tutulur.
    private readonly InputCallback _callback;
    private IntPtr _queue;
    private volatile bool _recording;

    public MacAudioRecorder()
    {
        _callback = OnInput;
    }

    public bool IsRecording => _recording;

    public event Action<double>? LevelChanged;

    public void Start()
    {
        if (_recording)
            throw new SpeechException("Kayıt zaten devam ediyor.");

        var format = new AudioStreamBasicDescription
        {
            SampleRate = IAudioRecorder.SampleRate,
            FormatId = FormatLinearPcm,
            FormatFlags = FlagsSignedPacked,
            BytesPerPacket = 2,
            FramesPerPacket = 1,
            BytesPerFrame = 2,
            ChannelsPerFrame = 1,
            BitsPerChannel = 16
        };

        // Geri çağırma AudioQueue'nun kendi iş parçacığında çalışır (run loop = null).
        var status = AudioQueueNewInput(ref format, _callback, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var queue);
        if (status != 0)
            throw new SpeechException(
                $"Mikrofon açılamadı (kod {status}). Bir mikrofonun bağlı ve etkin olduğundan emin olun.");

        _queue = queue;
        _pcm.TakeAll(); // Önceki kayıttan kalan veri varsa temizle.

        for (var i = 0; i < BufferCount; i++)
        {
            if (AudioQueueAllocateBuffer(_queue, BufferBytes, out var buffer) == 0)
                AudioQueueEnqueueBuffer(_queue, buffer, 0, IntPtr.Zero);
        }

        _recording = true;
        status = AudioQueueStart(_queue, IntPtr.Zero);
        if (status != 0)
        {
            _recording = false;
            DisposeQueue();
            throw new SpeechException($"Mikrofon kaydı başlatılamadı (kod {status}).");
        }
    }

    public RecordedAudio Stop()
    {
        if (!_recording) return _pcm.TakeAll();

        _recording = false;
        AudioQueueStop(_queue, true);
        DisposeQueue();
        return _pcm.TakeAll();
    }

    private void OnInput(IntPtr userData, IntPtr queue, IntPtr bufferPtr, IntPtr startTime,
        uint numberPacketDescriptions, IntPtr packetDescriptions)
    {
        try
        {
            var buffer = Marshal.PtrToStructure<AudioQueueBuffer>(bufferPtr);
            var size = (int)buffer.AudioDataByteSize;
            if (size > 0)
            {
                var bytes = new byte[size];
                Marshal.Copy(buffer.AudioData, bytes, 0, size);
                var level = _pcm.Append(bytes, size);
                LevelChanged?.Invoke(level);
            }

            // Tampon tekrar kuyruğa verilir; kayıt durdurulduysa verilmez.
            if (_recording)
                AudioQueueEnqueueBuffer(queue, bufferPtr, 0, IntPtr.Zero);
        }
        catch
        {
            // Yerel geri çağırmadan dışarı istisna sızmamalı (uygulama çöker).
        }
    }

    private void DisposeQueue()
    {
        if (_queue == IntPtr.Zero) return;
        AudioQueueDispose(_queue, true);
        _queue = IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_recording) Stop();
        DisposeQueue();
    }
}
