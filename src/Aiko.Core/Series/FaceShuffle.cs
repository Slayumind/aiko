namespace Aiko.Core.Series;

/// The chibi of Aiko at the title of the Personality page changes its face now and then (D-558):
/// every two to three seconds another face, picked at random from six, never the same one twice
/// in a row. Only while the page is in sight; the window decides that. The rolls come in, so a
/// test picks without chance. Rows: spec/cases/face-shuffle.
public static class FaceShuffle
{
    /// The faces it picks from, in this order: Error is not a mood for a settings page.
    public static readonly IReadOnlyList<AikoFace> Faces =
        [AikoFace.Fresh, AikoFace.Tired, AikoFace.Asleep, AikoFace.Working, AikoFace.Waiting, AikoFace.Done];

    /// The shortest wait before the next face, and how much longer it may be.
    public static readonly TimeSpan ShortestWait = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan LongerBy = TimeSpan.FromSeconds(1);

    /// How long the old face fades out before the new one comes.
    public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(180);

    /// The next face for a roll from 0 up to 1: one of the other five, so the face always changes.
    public static AikoFace Next(AikoFace now, double roll)
    {
        var others = Faces.Where(face => face != now).ToList();
        var at = (int)Math.Floor(Math.Clamp(roll, 0, 1) * others.Count);
        return others[Math.Min(at, others.Count - 1)];
    }

    /// How long the face stays for a roll from 0 up to 1: from two seconds up to three.
    public static TimeSpan Wait(double roll) => ShortestWait + LongerBy * Math.Clamp(roll, 0, 1);
}
