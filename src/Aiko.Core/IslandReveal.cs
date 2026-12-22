using Aiko.Core.Terminal;

namespace Aiko.Core;

/// When the island opens by itself (D-161): for a moment, when a session limit reaches its next step
/// on the way up. The steps are the ones that colour the ring (D-613), so the island opens when the
/// colour changes. The numbers are then in front of the person without a hover.
public static class IslandReveal
{
    public static readonly TimeSpan For = TimeSpan.FromSeconds(2);

    /// The environments whose limit reached a higher step between two sets of numbers. Going down
    /// after a reset is good news and says nothing. Numbers that were not known before, on the first
    /// report or after they went stale, do not count: the island would otherwise open every time
    /// Claude Code starts talking again.
    public static IReadOnlyList<string> Risen(IReadOnlyList<CardState> before, IReadOnlyList<CardState> after) =>
        [.. after.Where(card => StepOf(before.FirstOrDefault(old => old.Environment == card.Environment)) is { } was && StepOf(card) > was)
            .Select(card => card.Environment)];

    private static LimitStep? StepOf(CardState? card) =>
        card?.IconRow is { Tone: not LimitTone.Unknown } row ? BranchChips.Tone(row.Percent) : null;
}
