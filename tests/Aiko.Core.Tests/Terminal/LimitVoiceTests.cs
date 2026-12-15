using Aiko.Core.Terminal;

namespace Aiko.Core.Tests.Terminal;

/// The persona says once a step that the limit is near its end (D-614).
public class LimitVoiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private const string Input = """{"session_id":"s1","prompt":"go on"}""";

    private static LimitSnapshot Limit(int percent, int resetInHours = 30) =>
        new("Kodiaks", LimitSource.StatusLine, Now, [new LimitWindow(LimitKind.SevenDay, percent, Now.AddHours(resetInHours))]);

    [Fact]
    public void Below_75_percent_nothing_is_said()
    {
        Assert.Equal((null, null), LimitVoice.OnPrompt(Input, Limit(74), null, Now));
    }

    [Fact]
    public void Each_step_is_said_once_in_a_session()
    {
        var (first, heard) = LimitVoice.OnPrompt(Input, Limit(77), null, Now);
        Assert.Contains("weekly limit of this environment is at 77 %", first);
        Assert.Contains("Do not suggest moving the work to another environment", first);

        Assert.Equal((null, null), LimitVoice.OnPrompt(Input, Limit(80), heard, Now.AddMinutes(5)));

        var (close, _) = LimitVoice.OnPrompt(Input, Limit(92), heard, Now.AddMinutes(10));
        Assert.Contains("92 %", close);
    }

    [Fact]
    public void Another_session_hears_it_too()
    {
        var (_, heard) = LimitVoice.OnPrompt(Input, Limit(77), null, Now);
        var (other, _) = LimitVoice.OnPrompt("""{"session_id":"s2","prompt":"hi"}""", Limit(77), heard, Now);
        Assert.NotNull(other);
    }

    [Fact]
    public void A_new_window_of_the_limit_is_said_again()
    {
        var (_, heard) = LimitVoice.OnPrompt(Input, Limit(77, resetInHours: 2), null, Now);
        var later = Now.AddHours(3);
        var renewed = new LimitSnapshot("Kodiaks", LimitSource.StatusLine, later, [new LimitWindow(LimitKind.SevenDay, 78, later.AddDays(7))]);
        Assert.NotNull(LimitVoice.OnPrompt(Input, renewed, heard, later).Context);
    }

    [Fact]
    public void At_the_end_of_the_limit_the_session_cannot_answer_and_nothing_is_said()
    {
        Assert.Equal((null, null), LimitVoice.OnPrompt(Input, Limit(100), null, Now));
    }

    [Fact]
    public void Old_numbers_and_a_hook_without_a_session_say_nothing()
    {
        var old = new LimitSnapshot("Kodiaks", LimitSource.StatusLine, Now.AddDays(-2), [new LimitWindow(LimitKind.SevenDay, 90, Now.AddDays(3))]);
        Assert.Null(LimitVoice.OnPrompt(Input, old, null, Now).Context);
        Assert.Null(LimitVoice.OnPrompt("""{"prompt":"x"}""", Limit(90), null, Now).Context);
        Assert.Null(LimitVoice.OnPrompt(Input, null, null, Now).Context);
    }

    [Fact]
    public void The_prompt_hook_joins_the_limit_line_with_its_own()
    {
        var step = MemoryBridge.OnPrompt(Input, null, DateOnly.FromDateTime(Now.Date), given: null, Now, "limit line");
        Assert.Contains("limit line", step.Output);
    }
}
