namespace Aiko.Core.Series;

/// The chibi of Aiko in the first run and on the Personality page changes its face when the person
/// does something about her (D-656): another mood, picked at random from twelve, never the same one
/// twice in a row. The rolls come in, so a test picks without chance. Rows: spec/cases/face-shuffle.
public static class FaceShuffle
{
    /// The moods it picks from, in this order. They have no sign: a drop or a question mark is news
    /// about the work, and a settings page has none (D-669).
    public static readonly IReadOnlyList<AikoMood> Moods =
    [
        AikoMood.Neutral, AikoMood.Happy, AikoMood.Joy, AikoMood.Proud, AikoMood.Encouraging, AikoMood.Relaxed,
        AikoMood.Surprised, AikoMood.Admiration, AikoMood.Curious, AikoMood.Playful, AikoMood.Thinking, AikoMood.Confident,
    ];

    /// How long the old face fades out before the new one comes.
    public static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(180);

    /// The next face for a roll from 0 up to 1: one of the others, so the face always changes.
    public static AikoMood Next(AikoMood now, double roll)
    {
        var others = Moods.Where(mood => mood != now).ToList();
        var at = (int)Math.Floor(Math.Clamp(roll, 0, 1) * others.Count);
        return others[Math.Min(at, others.Count - 1)];
    }
}
