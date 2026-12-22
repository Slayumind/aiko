namespace Aiko.Core.Series;

/// The chibi of Aiko in the first run and on the Personality page changes its face when the person
/// does something about her (D-656): another face, picked at random from six, never the same one twice
/// in a row. The rolls come in, so a test picks without chance. Rows: spec/cases/face-shuffle.
public static class FaceShuffle
{
    /// The faces it picks from, in this order: Error is not a mood for a settings page.
    public static readonly IReadOnlyList<AikoFace> Faces =
        [AikoFace.Fresh, AikoFace.Tired, AikoFace.Asleep, AikoFace.Working, AikoFace.Waiting, AikoFace.Done];

    /// How long the old face fades out before the new one comes.
    public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(180);

    /// The next face for a roll from 0 up to 1: one of the other five, so the face always changes.
    public static AikoFace Next(AikoFace now, double roll)
    {
        var others = Faces.Where(face => face != now).ToList();
        var at = (int)Math.Floor(Math.Clamp(roll, 0, 1) * others.Count);
        return others[Math.Min(at, others.Count - 1)];
    }
}
