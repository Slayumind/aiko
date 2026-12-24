namespace Aiko.Core;

public enum ConfigVariable
{
    /// Leave CLAUDE_CONFIG_DIR as the terminal has it: Aiko knows nothing better.
    Keep,

    /// Set it to the folder of the environment.
    Set,

    /// Remove it, so Claude Code uses .claude the way it does with no variable at all. Setting it
    /// to .claude by hand is not the same: Claude Code then keeps .claude.json in another place.
    Clear,
}

/// What the shim does with one start of Claude Code.
public sealed record ShimPlan(AikoEnvironment? Environment, ConfigVariable Variable, string? ConfigDirectory, bool Explicit)
{
    public static readonly ShimPlan PassThrough = new(null, ConfigVariable.Keep, null, false);

    /// What the shim changes in the environment of Claude Code; a null value takes the variable out.
    /// CLAUDE_CONFIG_DIR points Claude Code at the folder of this environment. AIKO_ENVIRONMENT and
    /// AIKO_LAUNCH are read back by the session start hook, which says so when a command overrode a
    /// folder binding (D-163). The twin of ShimPlan.variableChanges.
    public IReadOnlyList<(string Name, string? Value)> VariableChanges
    {
        get
        {
            var changes = new List<(string Name, string? Value)>();
            switch (Variable)
            {
                case ConfigVariable.Set when ConfigDirectory is not null:
                    changes.Add((ClaudeConfigFolder.VariableName, ConfigDirectory));
                    break;
                case ConfigVariable.Clear:
                    changes.Add((ClaudeConfigFolder.VariableName, null));
                    break;
            }

            if (Environment is { } environment)
            {
                changes.Add((SessionReminder.EnvironmentVariable, environment.Name));
                changes.Add((SessionReminder.LaunchVariable, Explicit ? SessionReminder.LaunchedByCommand : "binding"));
            }

            return changes;
        }
    }
}

/// Decides which environment a start of Claude Code belongs to.
///
/// The shim is one program under several names. Started as "claude", it follows the project
/// folder bindings. Started as a command such as "aiko-work", it runs that environment whatever
/// the folder says: an explicit command wins over a binding (D-159).
///
/// configured is CLAUDE_CONFIG_DIR as the start has it. A folder that belongs to no environment was
/// chosen by hand, for example by a script that tries something in an empty folder: "claude" leaves
/// it alone, or the trial would change the real account.
public static class ShimLaunch
{
    public const string ClaudeName = "claude";

    public static ShimPlan Decide(
        string invokedAs,
        string workingDirectory,
        EnvironmentSettings settings,
        string userProfile,
        string? configured = null)
    {
        var name = Path.GetFileNameWithoutExtension(invokedAs);

        if (name.Equals(ClaudeName, StringComparison.OrdinalIgnoreCase))
        {
            if (IsChosenByHand(configured, settings, userProfile))
            {
                return ShimPlan.PassThrough;
            }

            var bound = ProjectBinding.EnvironmentFor(workingDirectory, settings, userProfile);
            return PlanFor(bound, userProfile, isExplicit: false);
        }

        var chosen = settings.Environments.FirstOrDefault(e => e.Command.Equals(name, StringComparison.OrdinalIgnoreCase));

        // A command left over from a renamed or removed environment. Starting Claude Code as it
        // is beats refusing to start at all.
        return chosen is null ? ShimPlan.PassThrough : PlanFor(chosen, userProfile, isExplicit: true);
    }

    /// A session of Aiko has the folder of its own environment in the variable: that is no choice of
    /// the person, and a binding of the project still wins over it.
    private static bool IsChosenByHand(string? configured, EnvironmentSettings settings, string userProfile) =>
        !string.IsNullOrWhiteSpace(configured)
        && !ClaudeConfigFolder.IsDefault(configured.Trim(), userProfile)
        && !settings.Environments.Any(one => one.ConfigDirectories.Any(folder => FolderPaths.Same(folder, configured)));

    private static ShimPlan PlanFor(AikoEnvironment? environment, string userProfile, bool isExplicit)
    {
        if (environment is null || environment.ConfigDirectories.Count == 0)
        {
            return ShimPlan.PassThrough;
        }

        var folder = environment.ConfigDirectories[0];
        return ClaudeConfigFolder.IsDefault(folder, userProfile)
            ? new ShimPlan(environment, ConfigVariable.Clear, null, isExplicit)
            : new ShimPlan(environment, ConfigVariable.Set, folder, isExplicit);
    }
}
