using Whisper.net.Ggml;

namespace SpeechApp.Services;

/// <summary>
/// Whisper model dosyalarının yerini bilir, eksikse Hugging Face'ten indirir.
/// Modeller kullanıcının uygulama veri klasöründe saklanır (repoya girmez).
/// </summary>
public sealed class WhisperModelManager
{
    public string ModelsFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "YMH219-SpeechApp", "models");

    public string GetModelPath(GgmlType type) =>
        Path.Combine(ModelsFolder, $"ggml-{type.ToString().ToLowerInvariant()}.bin");

    public bool IsDownloaded(GgmlType type)
    {
        var file = new FileInfo(GetModelPath(type));
        return file.Exists && file.Length > 1_000_000;
    }

    public long GetSizeBytes(GgmlType type)
    {
        var file = new FileInfo(GetModelPath(type));
        return file.Exists ? file.Length : 0;
    }

    /// <summary>Modeli indirir; ilerleme indirilen bayt sayısı olarak bildirilir.</summary>
    public async Task DownloadAsync(GgmlType type, IProgress<long> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(ModelsFolder);
        var target = GetModelPath(type);
        var temp = target + ".download";

        try
        {
            await using var source = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(type);
            await using (var destination = File.Create(temp))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    await destination.WriteAsync(buffer.AsMemory(0, read), ct);
                    total += read;
                    progress.Report(total);
                }
            }

            // Yarım kalan indirme model sanılmasın diye önce geçici dosyaya yazılır.
            File.Move(temp, target, overwrite: true);
        }
        catch (OperationCanceledException)
        {
            TryDelete(temp);
            throw;
        }
        catch (HttpRequestException ex)
        {
            TryDelete(temp);
            throw new SpeechException("Model indirilemedi. İnternet bağlantınızı kontrol edin.", ex);
        }
        catch (IOException ex)
        {
            TryDelete(temp);
            throw new SpeechException($"Model dosyası kaydedilemedi: {ex.Message}", ex);
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { /* yoksay */ }
    }
}
