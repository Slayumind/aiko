namespace Aiko.Core.Terminal;

/// The kind of a glitch in a text (D-614): letters swapped for noise, a slice moved aside with a
/// doubled edge, or letters that flicker out.
public enum GlitchKind
{
    Swap,
    Slice,
    Flicker,
}

/// One glitch: which text, from which letter, how many, what kind, and for how long.
public sealed record Glitch(int Text, int From, int Length, GlitchKind Kind, int Milliseconds, string Noise);

/// The glitches of the names of the environment shown as its limit runs out (D-614): rare from
/// 75 %, often from 90 %, and at 100 % also two letters that stay broken. The window ticks every
/// Tick milliseconds; Next says what breaks on this tick. The random source comes from the caller,
/// so a test can fix it.
public static class LimitGlitch
{
    /// One tick of the clock of the glitches.
    public const int Tick = 200;

    /// The letters a swap puts in place of the text.
    public const string NoiseLetters = "░▒▓█▚▞ｱｲｳｴｵｶｷｸｹｺ#%&@";

    /// How often a text of the environment breaks, in milliseconds on average; null: never.
    public static int? Every(LimitStep step) => step switch
    {
        LimitStep.Near => 20_000,
        LimitStep.Close => 4_000,
        LimitStep.Reached => 2_000,
        _ => null,
    };

    /// How many letters stay broken all the time.
    public static int Kept(LimitStep step) => step == LimitStep.Reached ? 2 : 0;

    /// What breaks on this tick among texts of these lengths, or null. A text may hold spaces: a
    /// glitch never starts on one.
    public static Glitch? Next(LimitStep step, IReadOnlyList<string> texts, Random random)
    {
        if (Every(step) is not { } every || texts.Count == 0 || random.NextDouble() >= (double)Tick / every)
        {
            return null;
        }

        var text = random.Next(texts.Count);
        if (Letter(texts[text], random) is not { } from)
        {
            return null;
        }

        var kind = (GlitchKind)random.Next(3);
        var length = Math.Min(kind == GlitchKind.Swap ? 3 : 2, texts[text].Length - from);
        var milliseconds = kind switch
        {
            GlitchKind.Slice => 90,
            GlitchKind.Flicker => 150,
            _ => 120,
        };
        return new Glitch(text, from, length, kind, milliseconds, Noise(length, random));
    }

    /// The letters that stay broken at 100 %: (text, letter) pairs, never in a text the caller
    /// keeps whole, such as the name of the session chosen.
    public static IReadOnlyList<(int Text, int Letter)> KeptLetters(LimitStep step, IReadOnlyList<string> texts, IReadOnlySet<int> whole, Random random)
    {
        var open = Enumerable.Range(0, texts.Count).Where(text => !whole.Contains(text) && texts[text].Trim().Length > 0).ToList();
        var kept = new List<(int, int)>();
        while (kept.Count < Kept(step) && open.Count > 0)
        {
            var text = open[random.Next(open.Count)];
            open.Remove(text);
            if (Letter(texts[text], random) is { } letter)
            {
                kept.Add((text, letter));
            }
        }

        return kept;
    }

    /// Noise letters for a swap.
    public static string Noise(int length, Random random) =>
        new([.. Enumerable.Range(0, length).Select(_ => NoiseLetters[random.Next(NoiseLetters.Length)])]);

    private static int? Letter(string text, Random random)
    {
        var letters = Enumerable.Range(0, text.Length).Where(at => !char.IsWhiteSpace(text[at])).ToList();
        return letters.Count == 0 ? null : letters[random.Next(letters.Count)];
    }
}
