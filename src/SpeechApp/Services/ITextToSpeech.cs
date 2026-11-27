using SpeechApp.Models;

namespace SpeechApp.Services;

public enum SpeechState
{
    Idle,
    Speaking,
    Paused
}

/// <summary>
/// Metni sesli okuyan servis. Platforma özel uygulamaları:
/// <see cref="MacTextToSpeech"/> (AVSpeechSynthesizer) ve <see cref="WindowsTextToSpeech"/> (System.Speech).
/// </summary>
public interface ITextToSpeech : IDisposable
{
    /// <summary>Okumanın anlık durumu (arayüz bunu periyodik olarak sorgular).</summary>
    SpeechState State { get; }

    IReadOnlyList<VoiceInfo> GetVoices();

    /// <param name="text">Okunacak metin.</param>
    /// <param name="voice">Ses; null ise sistem varsayılanı.</param>
    /// <param name="rate">Hız çarpanı: 0.5 (yavaş) – 1.0 (normal) – 2.0 (hızlı).</param>
    void Speak(string text, VoiceInfo? voice, double rate);

    void Pause();
    void Resume();
    void Stop();
}
