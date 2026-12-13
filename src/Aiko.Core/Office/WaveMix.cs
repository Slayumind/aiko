using System.Buffers.Binary;

namespace Aiko.Core.Office;

/// Puts short sounds into one, each at its time. It knows the one format the sounds of Aiko have: WAV,
/// 16 bit, stereo, 44.1 kHz (tools/make-retro-sounds.py writes them).
public static class WaveMix
{
    private const int Rate = 44100;
    private const int FrameBytes = 4;
    private const int HeaderBytes = 44;

    /// Null for no sounds, and when one of them has another format.
    public static byte[]? Of(IReadOnlyList<(double AtMs, byte[] Wave)> parts)
    {
        var sounds = new List<(int Start, ReadOnlyMemory<byte> Samples)>();
        foreach (var (at, wave) in parts)
        {
            if (Samples(wave) is not { } samples)
            {
                return null;
            }

            sounds.Add(((int)Math.Round(at * Rate / 1000) * 2, samples));
        }

        if (sounds.Count == 0)
        {
            return null;
        }

        var sum = new int[sounds.Max(s => s.Start + (s.Samples.Length / 2))];
        foreach (var (start, samples) in sounds)
        {
            var bytes = samples.Span;
            for (var i = 0; i < bytes.Length / 2; i++)
            {
                sum[start + i] += BinaryPrimitives.ReadInt16LittleEndian(bytes[(i * 2)..]);
            }
        }

        return Write(sum);
    }

    private static ReadOnlyMemory<byte>? Samples(byte[] wave)
    {
        var bytes = wave.AsSpan();
        if (wave.Length < HeaderBytes || !bytes[..4].SequenceEqual("RIFF"u8) || !bytes[8..16].SequenceEqual("WAVEfmt "u8)
            || BinaryPrimitives.ReadInt16LittleEndian(bytes[22..]) != 2 || BinaryPrimitives.ReadInt32LittleEndian(bytes[24..]) != Rate
            || BinaryPrimitives.ReadInt16LittleEndian(bytes[34..]) != 16 || !bytes[36..40].SequenceEqual("data"u8))
        {
            return null;
        }

        var length = Math.Min(BinaryPrimitives.ReadInt32LittleEndian(bytes[40..]), wave.Length - HeaderBytes);
        return length < 0 ? null : wave.AsMemory(HeaderBytes, length / FrameBytes * FrameBytes);
    }

    private static byte[] Write(int[] samples)
    {
        var wave = new byte[HeaderBytes + (samples.Length * 2)];
        var bytes = wave.AsSpan();
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[4..], wave.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[22..], 2);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[24..], Rate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[28..], Rate * FrameBytes);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[32..], FrameBytes);
        BinaryPrimitives.WriteInt16LittleEndian(bytes[34..], 16);
        "data"u8.CopyTo(bytes[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(bytes[40..], samples.Length * 2);
        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(bytes[(HeaderBytes + (i * 2))..], (short)Math.Clamp(samples[i], short.MinValue, short.MaxValue));
        }

        return wave;
    }
}
