using System.IO;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The numbers the shell shows, read from where they are kept: the snapshot files the bridge
/// writes, the answers of direct mode, and the settings. The rules for what a number means are in
/// Aiko.Core; this class only brings the sources together.
sealed class ShellNumbers(SnapshotWatcher watcher)
{
    /// Direct mode, once the shell has made it. In a check it has no answers: a check asks no server.
    public DirectPoller? Direct { get; set; }

    /// The reader of the limits of the agents beside Claude Code, once the shell has made it.
    public AgentLimitsWatch? Agents { get; set; }

    /// Every environment with the limits of all its agents, in the order the settings hold them.
    public IReadOnlyList<(string Environment, IReadOnlyList<AgentLimit> Agents)> Limits() =>
        [.. SettingsStore.LoadEnvironments().Environments.Select(environment =>
        {
            var claude = SnapshotFor(environment.Name);
            return (environment.Name, Agents?.All(environment, claude) ?? [new AgentLimit(AgentCatalog.ClaudeId, claude ?? LimitSnapshot.NoData(environment.Name))]);
        })];

    /// What the tooltip says: each environment by one of its agents (LimitBadge.Told), the one on its button
    /// in the window while somebody works there. An environment with nothing reported yet says so in words.
    public IReadOnlyList<CardState> Cards()
    {
        var now = DateTimeOffset.Now;
        return [.. Limits().Select(one =>
            CardState.From((LimitBadge.Told(one.Agents, now) ?? one.Agents[0]).Snapshot, now) with { Environment = one.Environment })];
    }

    /// The latest limits of Claude Code in one environment, from whichever source spoke last: direct mode
    /// is asked rarely, the status line speaks on every reply, so neither is always ahead. Null when
    /// nothing was reported yet. The settings are read every time: the window can rename an environment
    /// while Aiko runs, and the file is small.
    public LimitSnapshot? SnapshotFor(string environment)
    {
        var direct = Direct?.Latest;
        return EnvironmentSnapshots.Combine(SettingsStore.LoadEnvironments(), watcher.ByFile)
            .Where(snapshot => snapshot.Environment == environment)
            .Select(snapshot => direct is not null && direct.TryGetValue(environment, out var fromApi)
                ? LimitSnapshot.Newer(snapshot, fromApi)
                : snapshot)
            .FirstOrDefault();
    }

    /// Plan and sign-in per environment. Read when the card opens, not on every new number:
    /// .claude.json can be large, and neither the plan nor the sign-in changes between two answers.
    private IReadOnlyDictionary<string, CardAccount> _accounts = new Dictionary<string, CardAccount>();

    public void ReadAccounts() =>
        _accounts = SettingsStore.LoadEnvironments().Environments.ToDictionary(
            environment => environment.Name,
            environment => new CardAccount(
                ClaudeAccounts.Read(environment.ConfigDirectories[0]).PlanLabel,
                File.Exists(ClaudeInstall.CredentialsPathIn(ThisComputer.Platform, environment.ConfigDirectories[0]))));

    /// Environments where Aiko's line is not in the Claude Code settings, so no numbers can ever
    /// arrive. Worked out when the settings change rather than every time the card is drawn.
    private IReadOnlySet<string> _noAccess = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public void NoteWhereWeHaveNoAccess()
    {
        var missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var environment in SettingsStore.LoadEnvironments().Environments)
        {
            // Direct mode fetches the numbers itself, so the status line is not needed there.
            if (environment.DirectMode)
            {
                continue;
            }

            if (environment.ConfigDirectories.Any(folder => !ClaudeSettingsFile.HasOurLine(folder)))
            {
                missing.Add(environment.Name);
            }
        }

        _noAccess = missing;
    }
}
