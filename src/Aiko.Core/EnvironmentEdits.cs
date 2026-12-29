namespace Aiko.Core;

/// What one change in the settings window does to the environments (D-178, D-179, D-180).
///
/// Every change is applied at once and saved, so each one has to leave a list that makes sense on
/// its own: the ring and the default follow a renamed environment, a folder is bound to one
/// environment at most, and the environment in .claude cannot be removed.
public static class EnvironmentEdits
{
    public const int MaxNameLength = 40;

    public static NameProblem CheckName(EnvironmentSettings settings, string current, string wanted)
    {
        var name = wanted.Trim();
        if (name.Length == 0)
        {
            return NameProblem.Empty;
        }

        if (name.Length > MaxNameLength)
        {
            return NameProblem.TooLong;
        }

        return settings.Environments.Any(e => e.Name != current && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ? NameProblem.Taken
            : NameProblem.None;
    }

    /// Once the commands are installed, terminals and scripts know them by name, so a rename keeps
    /// the command and only suggests the new one (D-180). Before that the command follows the name.
    public static Renamed Rename(EnvironmentSettings settings, string current, string wanted, bool commandsInstalled)
    {
        var name = wanted.Trim();
        if (Find(settings, current) is not { } environment
            || name == current
            || CheckName(settings, current, name) != NameProblem.None)
        {
            return new Renamed(settings, null);
        }

        var kept = environment.Command;
        var byName = LaunchCommand.FromEnvironmentName(name);
        var renamed = environment with
        {
            Name = name,
            CustomCommand = commandsInstalled ? CustomOrNull(name, kept) : environment.CustomCommand,
        };

        var updated = settings with
        {
            Environments = settings.Environments.Select(e => e == environment ? renamed : e).ToList(),
            RingEnvironment = settings.RingEnvironment == current ? name : settings.RingEnvironment,
            DefaultEnvironment = settings.DefaultEnvironment == current ? name : settings.DefaultEnvironment,
        };

        var suggestion = commandsInstalled && byName != kept && CheckCommand(updated, name, byName) == CommandProblem.None
            ? byName
            : null;

        return new Renamed(updated, suggestion);
    }

    /// The command an environment brings into the checklist as the person's own. Once commands are
    /// installed the one in use is kept, the same rule as a rename in settings (D-180), so going
    /// through the checklist again cannot quietly turn aiko-work into aiko-work-kodiaks.
    public static string? StartingCommand(AikoEnvironment? existing, bool commandsInstalled) =>
        existing is null ? null
        : existing.CustomCommand ?? (commandsInstalled ? existing.Command : null);

    public static CommandProblem CheckCommand(EnvironmentSettings settings, string environment, string command) =>
        LaunchCommand.Check(command, settings.Environments.Where(e => e.Name != environment).Select(e => e.Command));

    public static EnvironmentSettings SetCommand(EnvironmentSettings settings, string environment, string command)
    {
        var wanted = command.Trim();
        if (CheckCommand(settings, environment, wanted) != CommandProblem.None)
        {
            return settings;
        }

        return Change(settings, environment, e => e with { CustomCommand = CustomOrNull(e.Name, wanted) });
    }

    public static EnvironmentSettings SetDirectMode(EnvironmentSettings settings, string environment, bool on) =>
        Change(settings, environment, e => e with { DirectMode = on });

    public static EnvironmentSettings SetPersona(EnvironmentSettings settings, string environment, bool on) =>
        Change(settings, environment, e => e with { Persona = on });

    public static EnvironmentSettings SetDefault(EnvironmentSettings settings, string environment) =>
        Find(settings, environment) is null ? settings : settings with { DefaultEnvironment = environment };

    /// An environment as the setup answers make it. What the setup does not ask about, such as the
    /// Office, stays from the environment that was there. connected: the accounts of other agents the
    /// person signed in to during the setup, by agent; they come beside the ones that were there.
    public static AikoEnvironment FromSetup(
        AikoEnvironment? before, string name, string folder, string? command, IReadOnlyList<string> projects, bool meetsAiko,
        IReadOnlyDictionary<string, string>? connected = null)
    {
        var kept = before ?? new AikoEnvironment(name, [folder]);
        return kept with
        {
            Name = name,
            ConfigDirectories = [folder],
            CustomCommand = command,
            ProjectFolders = projects,
            // "Later" never turns off what is on.
            Persona = kept.Persona || meetsAiko,
            AgentFolders = connected is { Count: > 0 } ? Beside(kept.AgentFolders, connected) : kept.AgentFolders,
        };
    }

    /// The account of an agent beside Claude Code: its folder, kept once the person has signed in.
    public static EnvironmentSettings Connect(EnvironmentSettings settings, string environment, string agent, string folder) =>
        Change(settings, environment, e => e with { AgentFolders = Beside(e.AgentFolders, new Dictionary<string, string> { [agent] = folder }) });

    /// The folders that were there with the new ones; a new one takes the place of the old one of its agent.
    private static Dictionary<string, string> Beside(IReadOnlyDictionary<string, string> kept, IReadOnlyDictionary<string, string> connected)
    {
        var folders = new Dictionary<string, string>(kept);
        foreach (var (agent, folder) in connected)
        {
            folders[agent] = folder;
        }

        return folders;
    }

    /// The agent of new conversations. Claude is stored as none, so the file stays as short as it was.
    public static EnvironmentSettings SetDefaultAgent(EnvironmentSettings settings, string environment, string agent) =>
        Change(settings, environment, e => e with { ChosenAgent = agent == AgentCatalog.ClaudeId ? null : agent });

    /// Every bound folder with its environment, sorted by folder. The order does not depend on the
    /// environment, so a row stays where it is when its environment changes.
    public static IReadOnlyList<Binding> Bindings(EnvironmentSettings settings) =>
        settings.Environments
            .SelectMany(e => e.ProjectFolders.Select(folder => new Binding(folder, e.Name)))
            .OrderBy(b => b.Folder, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// Binds the folder to this environment and takes it away from any other one.
    public static EnvironmentSettings Bind(EnvironmentSettings settings, string folder, string environment)
    {
        if (Find(settings, environment) is null || string.IsNullOrWhiteSpace(folder) || Office.OfficeFolders.IsOffice(settings, folder))
        {
            return settings;
        }

        return settings with
        {
            Environments = settings.Environments
                .Select(e =>
                {
                    var others = e.ProjectFolders.Where(f => !RealClaude.SameFolder(f, folder)).ToList();
                    return e with { ProjectFolders = e.Name == environment ? [.. others, folder] : others };
                })
                .ToList(),
        };
    }

    /// The Office folder of an environment stays bound to it (D-496).
    public static EnvironmentSettings Unbind(EnvironmentSettings settings, string folder) =>
        Office.OfficeFolders.IsOffice(settings, folder) ? settings : settings with
        {
            Environments = settings.Environments
                .Select(e => e with { ProjectFolders = e.ProjectFolders.Where(f => !RealClaude.SameFolder(f, folder)).ToList() })
                .ToList(),
        };

    /// The .claude folder belongs to VS Code and Claude Desktop too, so Aiko never lets it go.
    public static bool CanRemove(EnvironmentSettings settings, string environment, string userProfile) =>
        Find(settings, environment) is { } found && found != settings.First(userProfile);

    public static EnvironmentSettings Remove(EnvironmentSettings settings, string environment, string userProfile)
    {
        if (!CanRemove(settings, environment, userProfile))
        {
            return settings;
        }

        return settings with
        {
            Environments = settings.Environments.Where(e => e.Name != environment).ToList(),
            RingEnvironment = settings.RingEnvironment == environment ? null : settings.RingEnvironment,
            DefaultEnvironment = settings.DefaultEnvironment == environment ? null : settings.DefaultEnvironment,
        };
    }

    private static AikoEnvironment? Find(EnvironmentSettings settings, string name) =>
        settings.Environments.FirstOrDefault(e => e.Name == name);

    private static EnvironmentSettings Change(EnvironmentSettings settings, string environment, Func<AikoEnvironment, AikoEnvironment> change) =>
        Find(settings, environment) is null
            ? settings
            : settings with { Environments = settings.Environments.Select(e => e.Name == environment ? change(e) : e).ToList() };

    /// A command equal to the one the name makes is stored as none, so the file stays as short as it was.
    private static string? CustomOrNull(string name, string command) =>
        command == LaunchCommand.FromEnvironmentName(name) ? null : command;
}

public sealed record Renamed(EnvironmentSettings Settings, string? SuggestedCommand);

public sealed record Binding(string Folder, string Environment);

public enum NameProblem
{
    None,
    Empty,
    TooLong,
    Taken,
}
