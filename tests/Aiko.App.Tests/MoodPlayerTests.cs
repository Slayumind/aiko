using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The face Aiko has while nothing happens follows the limits (D-673). Which face is the rule of TrayMood;
/// here the player of the shell has to tell it, and to look again by itself after a reset.
public sealed class MoodPlayerTests
{
    private static readonly DateTimeOffset Later = DateTimeOffset.Now.AddHours(3);

    [Fact]
    public void She_is_tired_from_seventy_five_and_calm_again_below_it() => Play((player, told) =>
    {
        player.OnLimits(At(74, Later));
        Assert.Empty(told);

        player.OnLimits(At(75, Later));
        player.OnLimits(At(80, Later));
        Assert.Equal([new FaceNow(AikoFace.Tired, IsMoment: false)], told);

        player.OnLimits(At(10, Later));
        Assert.Equal(new FaceNow(AikoFace.Fresh, IsMoment: false), told[^1]);
    });

    [Fact]
    public void Without_a_persona_she_stays_calm() => Play((player, told) =>
    {
        player.OnLimits(At(100, Later));
        Assert.Empty(told);
    }, persona: false);

    /// Turned off while she is tired, she is calm at once.
    [Fact]
    public void A_persona_turned_off_takes_the_tired_face_away() => Play((player, told) =>
    {
        player.OnLimits(At(80, Later));
        player.Follow(Settings(persona: false));
        Assert.Equal(new FaceNow(AikoFace.Fresh, IsMoment: false), told[^1]);
    });

    /// A limit turns over with nobody at work, and no new number comes to say it.
    [Fact]
    public void After_a_reset_with_nobody_at_work_she_is_calm_by_herself() => Play((player, told) =>
    {
        var limits = At(80, DateTimeOffset.Now.AddSeconds(0.3));
        player.LimitsDue += () => player.OnLimits(limits);
        player.OnLimits(limits);
        Assert.Equal(AikoFace.Tired, told[^1].Face);

        var until = DateTime.UtcNow.AddSeconds(5);
        while (told[^1].Face != AikoFace.Fresh && DateTime.UtcNow < until)
        {
            Thread.Sleep(20);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        Assert.Equal(new FaceNow(AikoFace.Fresh, IsMoment: false), told[^1]);
    });

    private static void Play(Action<TrayMoodPlayer, List<FaceNow>> test, bool persona = true) => Window.Run(() =>
    {
        using var home = new TestHome();
        using var player = new TrayMoodPlayer(Dispatcher.CurrentDispatcher);
        var told = new List<FaceNow>();
        player.FaceChanged += told.Add;
        player.Follow(Settings(persona));
        test(player, told);
    });

    private static EnvironmentSettings Settings(bool persona) =>
        new([new AikoEnvironment("Main", [@"C:\made-up\.claude"]) { Persona = persona }]);

    private static IReadOnlyList<(string, IReadOnlyList<AgentLimit>)> At(int percent, DateTimeOffset resets) =>
        [("Main", [new AgentLimit(AgentCatalog.ClaudeId, new LimitSnapshot("Main", LimitSource.StatusLine, DateTimeOffset.Now, [new LimitWindow(LimitKind.FiveHour, percent, resets)]))])];
}
