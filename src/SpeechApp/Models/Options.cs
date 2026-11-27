using Whisper.net.Ggml;

namespace SpeechApp.Models;

/// <summary>Arayüzde seçilebilen Whisper modeli.</summary>
public sealed record ModelOption(GgmlType Type, string Label, int ApproxSizeMb)
{
    public static readonly IReadOnlyList<ModelOption> All = new[]
    {
        new ModelOption(GgmlType.Tiny, "Tiny — en hızlı", 75),
        new ModelOption(GgmlType.Base, "Base — önerilen", 142),
        new ModelOption(GgmlType.Small, "Small — en doğru", 466)
    };

    public override string ToString() => $"{Label} (~{ApproxSizeMb} MB)";
}

/// <summary>Konuşma tanıma dili.</summary>
public sealed record LanguageOption(string Code, string Label)
{
    public static readonly IReadOnlyList<LanguageOption> All = new[]
    {
        new LanguageOption("tr", "Türkçe"),
        new LanguageOption("en", "İngilizce"),
        new LanguageOption("auto", "Otomatik algıla")
    };

    public override string ToString() => Label;
}

/// <summary>Konuşma tanıma geçmişindeki tek bir sonuç.</summary>
public sealed record TranscriptEntry(DateTime Time, string Text, TimeSpan Duration)
{
    public override string ToString() => $"[{Time:HH:mm:ss}] ({Duration.TotalSeconds:0.0} sn) {Text}";
}
