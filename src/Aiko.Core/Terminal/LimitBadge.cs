namespace Aiko.Core.Terminal;

/// The one percentage in the title bar of the terminal: the limit that is closer to its end (D-296).
public readonly record struct LimitBadge(LimitKind Kind, int Percent, LimitTone Tone)
{
    private static readonly LimitKind[] Kinds = [LimitKind.FiveHour, LimitKind.SevenDay];

    /// When the named window turns over; null when it is not known.
    public DateTimeOffset? ResetsAt { get; init; }

    /// The agent whose limit it is, for its sign; empty where the environment has one agent.
    public string Agent { get; init; } = "";

    /// The one limit an environment shows: of its agents in use the one closer to its end (D-675), null when
    /// nobody works there. Equal ones name the first, the agent of the environment. An agent with no data
    /// leaves the place to the other, which keeps its sign. Rows: spec/cases/agent-limits, "nearest".
    public static LimitBadge? Nearest(IReadOnlyList<AgentLimit> agents, DateTimeOffset now) =>
        NearestAgent(agents, now) is { } nearest
            ? For(nearest.Snapshot, now)!.Value with { Agent = agents.Count > 1 ? nearest.Agent : "" }
            : null;

    private static AgentLimit? NearestAgent(IReadOnlyList<AgentLimit> agents, DateTimeOffset now) =>
        agents.Where(one => one.InUse && For(one.Snapshot, now) is not null).MaxBy(one => For(one.Snapshot, now)!.Value.Percent);

    /// The agent the tooltip names: the one of the limit the environment shows, and with nobody at work the
    /// one with the most room, so the line always has a number. Null when no agent has one. Rows:
    /// spec/cases/agent-limits, "told".
    public static AgentLimit? Told(IReadOnlyList<AgentLimit> agents, DateTimeOffset now) =>
        NearestAgent(agents, now)
        ?? agents.Where(one => For(one.Snapshot, now) is not null).MinBy(one => For(one.Snapshot, now)!.Value.Percent);

    /// The limit the window of the terminal speaks for: the one of the agent of the open talk, null when
    /// that agent has no numbers or is not in use. With no talk open (agent null), the one of Claude, as
    /// before there was another agent. Rows: spec/cases/agent-limits, "open".
    public static LimitBadge? Open(IReadOnlyList<AgentLimit> agents, string? agent, DateTimeOffset now)
    {
        var id = agent ?? AgentCatalog.ClaudeId;
        return agents.FirstOrDefault(one => one.Agent == id) is { InUse: true } found ? For(found.Snapshot, now) : null;
    }

    /// How full the freest agent of an environment is; null when no agent has numbers. Rows:
    /// spec/cases/agent-limits, "room".
    public static int? Room(IReadOnlyList<AgentLimit> agents, DateTimeOffset now)
    {
        var known = agents.Select(one => For(one.Snapshot, now)?.Percent).OfType<int>().ToList();
        return known.Count == 0 ? null : known.Min();
    }

    /// Null when nothing is known. When both windows are equally full, the five hour one is named:
    /// it is the one that turns over first.
    public static LimitBadge? For(LimitSnapshot snapshot, DateTimeOffset now)
    {
        LimitStatus? fullest = null;
        foreach (var kind in Kinds)
        {
            if (snapshot.StatusAt(now, kind) is { } status && (fullest is null || status.Percent > fullest.Value.Percent))
            {
                fullest = status;
            }
        }

        return fullest is { } chosen
            ? new LimitBadge(chosen.Kind, chosen.Percent, CardState.ToneFor(chosen.Percent, snapshot.FreshnessAt(now)))
            {
                ResetsAt = chosen.IsReset ? null : snapshot.WindowResetsAt(chosen.Kind),
            }
            : null;
    }
}

/// What is known of the limits of one agent of an environment (AIKO-716).
public sealed record AgentLimit(string Agent, LimitSnapshot Snapshot)
{
    /// Whether the person works with this agent now (Works). Only the limits of agents in use tire Aiko and
    /// stand on the button of the environment (D-675).
    public bool InUse { get; init; } = true;

    /// An agent is in use while a session of it runs in the window of Aiko. Claude Code also works outside
    /// it, in an editor or a terminal: outside says whether such a session is open, null when no hook can
    /// tell, and then it counts. Rows: spec/cases/agent-limits, "use".
    public static bool Works(string agent, bool runsHere, bool? outside) =>
        runsHere || (agent == AgentCatalog.ClaudeId && (outside ?? true));
}
