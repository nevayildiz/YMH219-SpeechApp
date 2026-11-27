namespace SpeechApp.Services;

/// <summary>Kullanıcıya doğrudan gösterilebilecek, anlaşılır mesajlı hata.</summary>
public sealed class SpeechException : Exception
{
    public SpeechException(string message, Exception? inner = null) : base(message, inner) { }
}
