using Aiko.Core.Series;

namespace Aiko.Core;

/// How the account of an agent other than Claude Code stands in one environment.
public enum AccountStage
{
    /// The program is not on this computer.
    NotInstalled,

    /// The environment has no folder for this agent yet.
    NotConnected,

    /// The program is being asked whether its folder is signed in.
    Checking,

    /// The sign-in page is open in the browser.
    Waiting,

    /// The person closed the page or cancelled.
    NotFinished,

    /// The folder is there, and its sign-in is gone.
    SignedOut,

    Connected,
}

/// What the pair of the account line does.
public enum AccountAction
{
    None,
    Install,
    SignIn,
    Cancel,
}

/// The line of one account: its state in words, a quiet line under it and its pair. Pair stands in the
/// frame of the account in the settings; Named stands in the keys line of the first run, where no frame
/// around it says whose account it is.
public sealed record AccountLine(string State, string Hint, AccountAction Action, KeyPair? Pair, KeyPair? Named)
{
    public static AccountLine Of(AccountStage stage, AgentDescription agent)
    {
        return stage switch
        {
            AccountStage.NotInstalled => With(Strings.AccountNotInstalled, AccountAction.Install, SettingsKeys.HowToInstall, Strings.ChecklistInstallAgent) with
            {
                Hint = Format(Strings.AccountNotInstalledHint, agent.Name),
            },
            AccountStage.NotConnected => With(Strings.AccountNotConnected, AccountAction.SignIn, SettingsKeys.AgentAccount(Strings.SettingsKeyConnect), Strings.ChecklistConnectAgent),
            AccountStage.Checking => new(Strings.AccountChecking, "", AccountAction.None, null, null),
            AccountStage.Waiting => new(
                Strings.AccountWaiting, Format(Strings.AccountWaitingHint, agent.Account?.Company ?? agent.Name), AccountAction.Cancel, KeyPairs.Cancel, KeyPairs.Cancel),
            AccountStage.NotFinished => With(Strings.AccountNotFinished, AccountAction.SignIn, SettingsKeys.AgentAccount(Strings.SettingsKeySignInAgain), Strings.ChecklistSignInAgentAgain),
            AccountStage.SignedOut => With(Strings.StateSignInNeeded, AccountAction.SignIn, SettingsKeys.AgentAccount(Strings.SettingsKeySignIn), Strings.ChecklistSignInAgent),
            _ => new(Strings.StateConnected, "", AccountAction.None, null, null),
        };

        AccountLine With(string state, AccountAction action, KeyPair pair, string named) =>
            new(state, "", action, pair, pair with { Verb = Format(named, agent.Name) });
    }

    private static string Format(string text, string name) => string.Format(System.Globalization.CultureInfo.InvariantCulture, text, name);
}

/// The accounts of the agents beside Claude Code: where the program is and which folder keeps the
/// sign-in of an environment. Aiko never reads what is in that folder: the program itself says
/// whether it is signed in.
public static class AgentAccounts
{
    /// The program on PATH, or in the first of its usual places. A place that ends in * is a folder
    /// of versions, and the newest one with the program counts: the desktop app of Codex keeps each
    /// version in a folder of its own, so the path is looked up again at every start.
    public static string? FindProgram(
        PlatformConventions platform,
        AgentAccount account,
        string freshPath,
        string userProfile,
        string localData,
        Func<string, bool> exists,
        Func<string, IReadOnlyList<string>> newestFirst)
    {
        var file = platform.ExecutableName(account.Program);
        var places = platform == PlatformConventions.Windows ? account.WindowsPlaces : account.MacPlaces;
        var onPath = freshPath
            .Split(platform.PathListSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => folder.Trim().Trim('"'))
            .Where(folder => folder.Length > 0);
        var usual = places
            .Select(place => place.Replace("{home}", userProfile, StringComparison.Ordinal).Replace("{local}", localData, StringComparison.Ordinal))
            .SelectMany(place => place.EndsWith('*') ? newestFirst(place[..^2]) : [place]);

        return onPath.Concat(usual).Select(folder => platform.Join(folder, file)).FirstOrDefault(exists);
    }

    /// The folder of an agent in an environment: the one it has, or the one it would get. Beside
    /// .claude-work it is .codex-work. The first environment never gets the folder the agent uses
    /// by itself: that one belongs to its own app, with whatever account is there; it gets one by
    /// the name of the environment, with a number when another environment has it.
    public static string FolderFor(
        PlatformConventions platform, AgentDescription agent, EnvironmentSettings settings, AikoEnvironment environment, string userProfile)
    {
        if (environment.AgentFolders.TryGetValue(agent.Id, out var kept))
        {
            return kept;
        }

        if (Beside(platform, agent, environment, userProfile) is { } beside)
        {
            return beside;
        }

        var taken = settings.Environments
            .Where(other => other.Name != environment.Name)
            .Select(other => other.AgentFolders.GetValueOrDefault(agent.Id) ?? Beside(platform, agent, other, userProfile))
            .OfType<string>()
            .ToList();
        var slug = LaunchCommand.Slug(environment.Name);
        var stem = platform.Join(userProfile, agent.ConfigFolder + "-" + (slug.Length > 0 ? slug : "env"));
        var folder = stem;
        for (var n = 2; taken.Any(other => RealClaude.SameFolder(other, folder)); n++)
        {
            folder = stem + "-" + n;
        }

        return folder;
    }

    /// .codex-work for .claude-work; null for .claude and for a folder with a name of its own.
    private static string? Beside(PlatformConventions platform, AgentDescription agent, AikoEnvironment environment, string userProfile)
    {
        var prefix = platform.Join(userProfile, ClaudeConfigFolder.DefaultFolderName);
        var folder = environment.ConfigDirectories[0].TrimEnd('\\', '/');
        return folder.Length > prefix.Length && folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? platform.Join(userProfile, agent.ConfigFolder + folder[prefix.Length..])
            : null;
    }
}
