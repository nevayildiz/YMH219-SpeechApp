namespace SpeechApp.Services;

/// <summary>
/// Kayıt sırasında gelen PCM parçalarını iş parçacığı güvenli şekilde biriktirir ve
/// her parçanın seviyesini hesaplar. Platform kaydedicileri bu sınıfı ortak kullanır.
/// </summary>
internal sealed class PcmBuffer
{
    private readonly object _lock = new();
    private readonly MemoryStream _data = new();
    private double _peak;

    /// <summary>Parçayı ekler ve parçanın 0–1 arası tepe seviyesini döner.</summary>
    public double Append(byte[] buffer, int count)
    {
        var level = PeakOf(buffer, count);
        lock (_lock)
        {
            _data.Write(buffer, 0, count);
            _peak = Math.Max(_peak, level);
        }
        return level;
    }

    public RecordedAudio TakeAll()
    {
        lock (_lock)
        {
            var result = new RecordedAudio(_data.ToArray(), _peak);
            _data.SetLength(0);
            _peak = 0;
            return result;
        }
    }

    private static double PeakOf(byte[] buffer, int count)
    {
        var max = 0;
        for (var i = 0; i + 1 < count; i += 2)
        {
            var sample = Math.Abs((int)BitConverter.ToInt16(buffer, i));
            if (sample > max) max = sample;
        }
        return max / 32768.0;
    }
}
