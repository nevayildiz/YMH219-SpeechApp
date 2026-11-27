using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SpeechApp.Interop;
using SpeechApp.Models;

namespace SpeechApp.Services;

/// <summary>
/// macOS'ta AVFoundation'ın AVSpeechSynthesizer sınıfıyla metin okuma.
/// Tüm çağrılar UI (ana) iş parçacığından yapılmalıdır.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed class MacTextToSpeech : ITextToSpeech
{
    private const string AVFoundationPath = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";

    // AVSpeechBoundaryImmediate: duraklatma/durdurma hemen gerçekleşsin.
    private const nint BoundaryImmediate = 0;

    // AVSpeechUtterance.rate: 0.0 – 1.0 arası, varsayılan 0.5.
    private const float DefaultRate = 0.5f;

    private IntPtr _synthesizer;

    public MacTextToSpeech()
    {
        try
        {
            NativeLibrary.Load(AVFoundationPath); // Sınıfların bulunabilmesi için çerçeve yüklenir.
        }
        catch (Exception ex)
        {
            throw new SpeechException("AVFoundation çerçevesi yüklenemedi; metin okuma kullanılamıyor.", ex);
        }

        var cls = ObjC.GetClass("AVSpeechSynthesizer");
        if (cls == IntPtr.Zero)
            throw new SpeechException("Bu macOS sürümünde AVSpeechSynthesizer bulunamadı.");

        // [[AVSpeechSynthesizer alloc] init] → sahipliği bizde, Dispose'da release edilir.
        _synthesizer = ObjC.Send(ObjC.Send(cls, ObjC.Sel("alloc")), ObjC.Sel("init"));
        if (_synthesizer == IntPtr.Zero)
            throw new SpeechException("Metin okuma motoru başlatılamadı.");
    }

    public SpeechState State
    {
        get
        {
            if (_synthesizer == IntPtr.Zero) return SpeechState.Idle;
            if (ObjC.SendBool(_synthesizer, ObjC.Sel("isPaused"))) return SpeechState.Paused;
            if (ObjC.SendBool(_synthesizer, ObjC.Sel("isSpeaking"))) return SpeechState.Speaking;
            return SpeechState.Idle;
        }
    }

    public IReadOnlyList<VoiceInfo> GetVoices()
    {
        using var pool = new ObjC.AutoreleasePool();

        var voices = new List<VoiceInfo>();
        var array = ObjC.Send(ObjC.GetClass("AVSpeechSynthesisVoice"), ObjC.Sel("speechVoices"));
        if (array == IntPtr.Zero) return voices;

        var count = ObjC.SendCount(array, ObjC.Sel("count"));
        for (nuint i = 0; i < count; i++)
        {
            var voice = ObjC.SendIndex(array, ObjC.Sel("objectAtIndex:"), i);
            voices.Add(new VoiceInfo(
                Id: ObjC.FromNSString(ObjC.Send(voice, ObjC.Sel("identifier"))),
                Name: ObjC.FromNSString(ObjC.Send(voice, ObjC.Sel("name"))),
                Language: ObjC.FromNSString(ObjC.Send(voice, ObjC.Sel("language")))));
        }

        // Türkçe sesler en üstte, sonra dile ve ada göre sıralı
        return voices
            .OrderByDescending(v => v.IsTurkish)
            .ThenBy(v => v.Language)
            .ThenBy(v => v.Name)
            .ToList();
    }

    public void Speak(string text, VoiceInfo? voice, double rate)
    {
        EnsureNotDisposed();
        Stop();

        using var pool = new ObjC.AutoreleasePool();

        var utterance = ObjC.SendPtr(ObjC.GetClass("AVSpeechUtterance"),
            ObjC.Sel("speechUtteranceWithString:"), ObjC.ToNSString(text));
        if (utterance == IntPtr.Zero)
            throw new SpeechException("Okunacak metin hazırlanamadı.");

        // 1.0x → 0.5 (varsayılan); 2.0x → 1.0 (en hızlı); 0.5x → 0.25
        var avRate = (float)Math.Clamp(DefaultRate * rate, 0.0, 1.0);
        ObjC.SendFloat(utterance, ObjC.Sel("setRate:"), avRate);

        if (voice is not null)
        {
            var avVoice = ObjC.SendPtr(ObjC.GetClass("AVSpeechSynthesisVoice"),
                ObjC.Sel("voiceWithIdentifier:"), ObjC.ToNSString(voice.Id));
            if (avVoice != IntPtr.Zero)
                ObjC.SendPtr(utterance, ObjC.Sel("setVoice:"), avVoice);
        }

        // Sentezleyici, okuma bitene kadar utterance nesnesini kendisi tutar.
        ObjC.SendPtr(_synthesizer, ObjC.Sel("speakUtterance:"), utterance);
    }

    public void Pause()
    {
        EnsureNotDisposed();
        ObjC.SendBoolInt(_synthesizer, ObjC.Sel("pauseSpeakingAtBoundary:"), BoundaryImmediate);
    }

    public void Resume()
    {
        EnsureNotDisposed();
        ObjC.SendBool(_synthesizer, ObjC.Sel("continueSpeaking"));
    }

    public void Stop()
    {
        if (_synthesizer == IntPtr.Zero) return;
        ObjC.SendBoolInt(_synthesizer, ObjC.Sel("stopSpeakingAtBoundary:"), BoundaryImmediate);
    }

    private void EnsureNotDisposed()
    {
        if (_synthesizer == IntPtr.Zero)
            throw new ObjectDisposedException(nameof(MacTextToSpeech));
    }

    public void Dispose()
    {
        if (_synthesizer == IntPtr.Zero) return;
        Stop();
        ObjC.Send(_synthesizer, ObjC.Sel("release"));
        _synthesizer = IntPtr.Zero;
    }
}
