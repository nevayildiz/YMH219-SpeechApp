namespace SpeechApp.Services;

/// <summary>Çalışılan işletim sistemine uygun servis uygulamasını seçer.</summary>
public static class SpeechServiceFactory
{
    public static ITextToSpeech CreateTextToSpeech()
    {
        if (OperatingSystem.IsMacOS())
            return new MacTextToSpeech();
        if (OperatingSystem.IsWindows())
            return new WindowsTextToSpeech();

        throw new SpeechException("Metin okuma bu işletim sisteminde desteklenmiyor (yalnızca macOS ve Windows).");
    }

    public static IAudioRecorder CreateRecorder()
    {
        if (OperatingSystem.IsMacOS())
            return new MacAudioRecorder();
        if (OperatingSystem.IsWindows())
            return new WindowsAudioRecorder();

        throw new SpeechException("Mikrofon kaydı bu işletim sisteminde desteklenmiyor (yalnızca macOS ve Windows).");
    }
}
