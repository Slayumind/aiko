using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Terminal;

/// The glitches of a limit (D-614). Cases: spec/cases/limit-glitch.
public class LimitGlitchTests
{
    [Fact]
    public void Every_step_breaks_as_often_as_the_cases_say()
    {
        var cases = SpecCases.Json("limit-glitch");
        Assert.Equal(LimitGlitch.Tick, cases.GetProperty("tick").GetInt32());
        foreach (var row in cases.GetProperty("steps").EnumerateArray())
        {
            var step = Enum.Parse<LimitStep>(row.GetProperty("step").GetString()!, ignoreCase: true);
            var every = row.GetProperty("every");
            Assert.Equal(every.ValueKind == System.Text.Json.JsonValueKind.Null ? null : every.GetInt32(), LimitGlitch.Every(step));
            Assert.Equal(row.GetProperty("kept").GetInt32(), LimitGlitch.Kept(step));
        }
    }

    [Fact]
    public void A_glitch_starts_on_a_letter_and_stays_inside_its_text()
    {
        string[] texts = ["kodiaks", "Clocks", "a b", " "];
        var random = new Random(7);
        var seen = new HashSet<GlitchKind>();
        for (var tick = 0; tick < 5000; tick++)
        {
            if (LimitGlitch.Next(LimitStep.Reached, texts, random) is not { } glitch)
            {
                continue;
            }

            var text = texts[glitch.Text];
            Assert.False(char.IsWhiteSpace(text[glitch.From]));
            Assert.InRange(glitch.From + glitch.Length, 1, text.Length);
            Assert.InRange(glitch.Milliseconds, 90, 150);
            Assert.Equal(glitch.Length, glitch.Noise.Length);
            seen.Add(glitch.Kind);
        }

        Assert.Equal(3, seen.Count);
    }

    [Fact]
    public void Below_its_step_nothing_breaks()
    {
        var random = new Random(1);
        Assert.All(Enumerable.Range(0, 1000), _ => Assert.Null(LimitGlitch.Next(LimitStep.Plain, ["Clocks"], random)));
    }

    [Fact]
    public void The_letters_that_stay_broken_skip_the_text_kept_whole()
    {
        var random = new Random(3);
        for (var round = 0; round < 200; round++)
        {
            var kept = LimitGlitch.KeptLetters(LimitStep.Reached, ["Clocks", "kodiaks", "gpa"], new HashSet<int> { 0 }, random);
            Assert.Equal(2, kept.Count);
            Assert.DoesNotContain(kept, letter => letter.Text == 0);
        }

        Assert.Empty(LimitGlitch.KeptLetters(LimitStep.Close, ["Clocks", "gpa"], new HashSet<int>(), random));
    }
}
