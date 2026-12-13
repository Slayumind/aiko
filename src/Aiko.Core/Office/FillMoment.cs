namespace Aiko.Core.Office;

/// The moment the divisions of a bar light up one by one, and how it sounds when a release ships
/// (D-591, D-630). Few divisions go at the usual step; many go faster, so the bar is full in three
/// seconds at most. The note climbs with the fill, whatever the count, and the reward comes one step
/// after the last division. Rows: spec/cases/fill-moment.
public sealed record FillMoment(int Count, double UsualStepMs)
{
    public const double LongestMs = 3000;

    /// Two notes closer than this are heard as a buzz.
    public const double ClosestNotesMs = 90;

    public const int HighestNote = 8;

    public const string RewardFile = "reward.wav";

    /// The file of a note, 1 to 8, in Assets/Sounds of the app.
    public static string NoteFile(int note) => $"step{note}.wav";

    public double StepMs => Count > 0 ? Math.Min(UsualStepMs, LongestMs / Count) : UsualStepMs;

    /// The reward alone when there is nothing to fill.
    public double RewardAtMs => Count > 0 ? (Count + 1) * StepMs : 0;

    /// The divisions that sound, from 1, each with its note.
    public IReadOnlyList<(int Division, int Note)> Notes
    {
        get
        {
            var notes = new List<(int, int)>();
            var last = 0;
            for (var division = 1; division <= Count; division++)
            {
                if (last > 0 && (division - last) * StepMs < ClosestNotesMs)
                {
                    continue;
                }

                last = division;
                notes.Add((division, Count == 1 ? HighestNote : 1 + ((division - 1) * (HighestNote - 1) / (Count - 1))));
            }

            return notes;
        }
    }

    /// How many divisions are lit so many ms after the start: the first one after one step.
    public int LitAt(double elapsedMs) => Math.Clamp((int)Math.Floor(elapsedMs / StepMs), 0, Count);

    /// The whole moment as one sound, so the notes keep their time and none cuts another off. read
    /// gives a file of the app. Null when a file is not a sound the mix knows.
    public byte[]? Sound(Func<string, byte[]> read)
    {
        var notes = Enumerable.Range(1, HighestNote).ToDictionary(note => note, note => new Lazy<byte[]>(() => read(NoteFile(note))));
        return WaveMix.Of([.. Notes.Select(n => (n.Division * StepMs, notes[n.Note].Value)), (RewardAtMs, read(RewardFile))]);
    }

    /// The moment without motion: the bar is full at once, and only the reward sounds.
    public static FillMoment Still(double usualStepMs) => new(0, usualStepMs);
}
