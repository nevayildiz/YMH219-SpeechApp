using System.Text;
using Whisper.net;

namespace SpeechApp.Services;

/// <summary>
/// Whisper.net (whisper.cpp) ile çevrimdışı konuşma tanıma. Model bir kez yüklenip
/// sonraki çevirilerde yeniden kullanılır. Ağır işlem arka plan iş parçacığında çalışır.
/// </summary>
public sealed class WhisperSpeechToText : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private WhisperFactory? _factory;
    private string? _loadedModelPath;

    /// <summary>16 kHz mono WAV akışını metne çevirir.</summary>
    public async Task<string> TranscribeAsync(string modelPath, Stream wav, string language, CancellationToken ct)
    {
        if (!File.Exists(modelPath))
            throw new SpeechException("Konuşma tanıma modeli bulunamadı. Önce \"Modeli İndir\" düğmesiyle modeli indirin.");

        await _lock.WaitAsync(ct);
        try
        {
            return await Task.Run(async () =>
            {
                var factory = GetFactory(modelPath);
                using var processor = factory.CreateBuilder()
                    .WithLanguage(language)
                    .Build();

                var text = new StringBuilder();
                await foreach (var segment in processor.ProcessAsync(wav, ct))
                {
                    var part = segment.Text.Trim();
                    if (IsNoise(part)) continue;
                    if (text.Length > 0) text.Append(' ');
                    text.Append(part);
                }
                return text.ToString();
            }, ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private WhisperFactory GetFactory(string modelPath)
    {
        if (_factory is not null && _loadedModelPath == modelPath)
            return _factory;

        _factory?.Dispose();
        _factory = null;
        try
        {
            _factory = WhisperFactory.FromPath(modelPath);
            _loadedModelPath = modelPath;
            return _factory;
        }
        catch (Exception ex)
        {
            throw new SpeechException(
                "Model dosyası yüklenemedi; dosya bozuk olabilir. Modeli yeniden indirmeyi deneyin.", ex);
        }
    }

    /// <summary>Whisper'ın sessizlikte ürettiği "[BLANK_AUDIO]", "(müzik)" gibi etiketleri ayıklar.</summary>
    private static bool IsNoise(string part) =>
        string.IsNullOrWhiteSpace(part)
        || (part.StartsWith('[') && part.EndsWith(']'))
        || (part.StartsWith('(') && part.EndsWith(')'));

    public void Dispose()
    {
        _factory?.Dispose();
        _factory = null;
        _lock.Dispose();
    }
}
