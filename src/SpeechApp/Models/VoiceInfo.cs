namespace SpeechApp.Models;

/// <summary>İşletim sisteminde yüklü bir okuma sesi.</summary>
public sealed record VoiceInfo(string Id, string Name, string Language)
{
    public bool IsTurkish => Language.StartsWith("tr", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Name} ({Language})";
}
