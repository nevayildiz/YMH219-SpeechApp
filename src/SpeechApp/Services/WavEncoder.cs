using System.Text;

namespace SpeechApp.Services;

/// <summary>Ham 16 bit mono PCM veriyi WAV (RIFF) biçimine sarar.</summary>
public static class WavEncoder
{
    public static MemoryStream ToWav(byte[] pcm16, int sampleRate)
    {
        const short channels = 1;
        const short bitsPerSample = 16;
        var blockAlign = (short)(channels * bitsPerSample / 8);
        var byteRate = sampleRate * blockAlign;

        var stream = new MemoryStream(44 + pcm16.Length);
        using (var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + pcm16.Length);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));

            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);            // fmt bloğu uzunluğu
            w.Write((short)1);      // PCM
            w.Write(channels);
            w.Write(sampleRate);
            w.Write(byteRate);
            w.Write(blockAlign);
            w.Write(bitsPerSample);

            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(pcm16.Length);
            w.Write(pcm16);
        }

        stream.Position = 0;
        return stream;
    }
}
