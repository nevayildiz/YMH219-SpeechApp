using System.Runtime.Versioning;
using System.Speech.Synthesis;
using SpeechApp.Models;
using VoiceInfo = SpeechApp.Models.VoiceInfo; // System.Speech.Synthesis.VoiceInfo ile çakışmasın

namespace SpeechApp.Services;

/// <summary>Windows'ta föyde önerilen System.Speech (SpeechSynthesizer) ile metin okuma.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsTextToSpeech : ITextToSpeech
{
    private readonly SpeechSynthesizer _synth = new();

    public WindowsTextToSpeech()
    {
        _synth.SetOutputToDefaultAudioDevice();
    }

    public SpeechState State => _synth.State switch
    {
        SynthesizerState.Speaking => SpeechState.Speaking,
        SynthesizerState.Paused => SpeechState.Paused,
        _ => SpeechState.Idle
    };

    public IReadOnlyList<VoiceInfo> GetVoices() =>
        _synth.GetInstalledVoices()
            .Where(v => v.Enabled)
            .Select(v => new VoiceInfo(v.VoiceInfo.Name, v.VoiceInfo.Name, v.VoiceInfo.Culture.Name))
            .OrderByDescending(v => v.IsTurkish)
            .ThenBy(v => v.Name)
            .ToList();

    public void Speak(string text, VoiceInfo? voice, double rate)
    {
        Stop();
        if (voice is not null)
            _synth.SelectVoice(voice.Id);

        // SpeechSynthesizer.Rate: -10 … 10 (0 = normal)
        var scaled = rate >= 1 ? (rate - 1) * 10 : (rate - 1) * 20;
        _synth.Rate = (int)Math.Clamp(Math.Round(scaled), -10, 10);
        _synth.SpeakAsync(text);
    }

    public void Pause()
    {
        if (_synth.State == SynthesizerState.Speaking) _synth.Pause();
    }

    public void Resume()
    {
        if (_synth.State == SynthesizerState.Paused) _synth.Resume();
    }

    public void Stop()
    {
        // Duraklatılmış okuma iptal edilmeden önce devam ettirilmelidir.
        if (_synth.State == SynthesizerState.Paused) _synth.Resume();
        _synth.SpeakAsyncCancelAll();
    }

    public void Dispose()
    {
        Stop();
        _synth.Dispose();
    }
}
