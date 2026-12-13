using System.Buffers.Binary;
using Aiko.Core.Office;

namespace Aiko.Core.Tests;

/// The moment a release ships: when each division lights up and sounds, and the one sound mixed from
/// the notes and the reward (D-630).
public class FillMomentTests
{
    [Fact]
    public void Every_moment_case_steps_and_sounds_the_same_way()
    {
        var cases = SpecCases.Json("fill-moment");
        var usual = cases.GetProperty("usual").GetDouble();
        foreach (var row in cases.GetProperty("moments").EnumerateArray())
        {
            var count = row.GetProperty("count").GetInt32();
            var moment = new FillMoment(count, usual);

            Assert.Equal(row.GetProperty("step").GetDouble(), moment.StepMs, 3);
            Assert.Equal(row.GetProperty("notes").EnumerateArray().Select(n => n.GetString()), moment.Notes.Select(n => $"{n.Division}:{n.Note}"));
            Assert.Equal(row.GetProperty("reward").GetDouble(), moment.RewardAtMs, 3);
            foreach (var at in row.GetProperty("lit").EnumerateArray())
            {
                Assert.Equal(at[1].GetInt32(), moment.LitAt(at[0].GetDouble()));
            }
        }
    }

    [Fact]
    public void Sounds_are_added_at_their_time_and_never_wrap_around()
    {
        var loud = Wave(20000, 20000);
        var mixed = WaveMix.Of([(0, loud), (1000.0 / 44100, loud)])!;

        // Two frames each, the second one frame later: 20000, 40000 held at the top, 20000.
        Assert.Equal([20000, short.MaxValue, 20000], Left(mixed));
        Assert.Null(WaveMix.Of([]));
        Assert.Null(WaveMix.Of([(0, [1, 2, 3])]));
    }

    [Fact]
    public void The_whole_moment_is_mixed_from_the_files_of_the_app()
    {
        var sounds = Path.Combine(SpecCases.Repository(), "src", "Aiko.App", "Assets", "Sounds");
        var moment = new FillMoment(20, 160);

        var mixed = moment.Sound(file => File.ReadAllBytes(Path.Combine(sounds, file)))!;

        var reward = Left(File.ReadAllBytes(Path.Combine(sounds, FillMoment.RewardFile))).Count;
        Assert.Equal((int)Math.Round(moment.RewardAtMs * 44.1) + reward, Left(mixed).Count);
        for (var note = 1; note <= FillMoment.HighestNote; note++)
        {
            Assert.True(File.Exists(Path.Combine(sounds, FillMoment.NoteFile(note))));
        }
    }

    private static byte[] Wave(params short[] left)
    {
        using var bytes = new MemoryStream();
        using var w = new BinaryWriter(bytes);
        w.Write("RIFF"u8); w.Write(36 + left.Length * 4); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)2);
        w.Write(44100); w.Write(44100 * 4); w.Write((short)4); w.Write((short)16); w.Write("data"u8); w.Write(left.Length * 4);
        foreach (var value in left) { w.Write(value); w.Write(value); }
        return bytes.ToArray();
    }

    private static List<short> Left(byte[] wave) =>
        Enumerable.Range(0, (wave.Length - 44) / 4).Select(i => BinaryPrimitives.ReadInt16LittleEndian(wave.AsSpan(44 + i * 4))).ToList();
}
