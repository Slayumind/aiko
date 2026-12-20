using System.Diagnostics;
using System.IO;
using System.Windows;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// How a session gets its real terminal: why it may not start (D-421), and the command line of Claude Code or a shell.
sealed partial class TerminalHost
{
    /// The terminal of a session, started the first time the session is shown.
    private TerminalSurface? TerminalOf(TerminalSession session)
    {
        if (_terminals.TryGetValue(session.Id, out var known))
        {
            return known;
        }

        if (_problems.ContainsKey(session.Id))
        {
            return null;
        }

        // A session whose folder is gone does not start somewhere else: Claude Code would not find
        // its conversation there, and a command line would open in a folder nobody chose.
        if (!Directory.Exists(session.Folder))
        {
            _problems[session.Id] = (StartProblem.FolderGone, 0);
            return null;
        }

        if (Launch(session) is not { } launch)
        {
            _problems[session.Id] = (StartProblem.NoClaude, 0);
            return null;
        }

        var terminal = new TerminalSurface(launch, blocks: session.Kind == SessionKind.Shell);
        terminal.Exited += code => Ended(session.Id, code);
        terminal.StartFailed += error =>
        {
            TerminalLog.StartFailed(session.Environment, session.Kind == SessionKind.Shell, error);
            // Let go the way a closed session is: out of the panel, and the pseudo console closed.
            if (_terminals.Remove(session.Id, out var failed))
            {
                _panel.Release(failed);
                failed.Close();
            }

            _problems[session.Id] = (StartProblem.Failed, error);
            Draw();
        };
        if (terminal.Blocks is { } blocks)
        {
            blocks.Folder = session.Folder;
            blocks.ExplainAsked += (block, output) => Ask(
                session,
                ShellAsk.Explain(ShellLaunch.Find().Name, block.Command, block.ExitCode ?? 1, output, Language()),
                answer => blocks.ShowExplanation(block.StartedAt, answer));
            terminal.FindClosed += () => _panel.Editor.FocusText();
        }

        terminal.FullScreenChanged += on =>
        {
            // vim and less read the keys themselves; back in the blocks, the editor has them again.
            if (!on && _model.Session(_sessions)?.Id == session.Id)
            {
                _panel.Editor.FocusText();
            }
        };
        terminal.DrawnFirst += () =>
        {
            // The loader gives way to the terminal; the keys stay with the editor.
            Draw();
            if (_model.Session(_sessions)?.Id == session.Id)
            {
                _panel.Editor.FocusText();
            }
        };
        if (session.Kind == SessionKind.Agent)
        {
            terminal.TitleChanged += title => TitleCame(session.Id, title);
            terminal.Typed += () => Typed(session.Id);
        }

        _terminals[session.Id] = terminal;
        // An event left from an earlier run is not news, but the conversation it names stays.
        FollowConversation(session.Id, TerminalEvents.LastConversation(session.Id));
        Forget(session.Id);
        _events.Forget(session.Id);
        _seenAt[session.Id] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var shell = session.Kind == SessionKind.Shell;
        TerminalLog.Started(session.Environment, shell, session.Started);
        if (!shell && !session.Started)
        {
            // From now on the conversation is Claude Code's, and the next start resumes it.
            _sessions = _sessions.MarkStarted(session.Id);
        }

        _sessions = _sessions.Used(session.Id, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Save();
        return terminal;
    }

    /// The official page on installing the agent of the open session.
    private string InstallPage() =>
        (_model.Session(_sessions) is { } session ? AgentOf(session).Account?.InstallPage : null) ?? "https://code.claude.com/docs/en/setup";

    private static AgentDescription AgentOf(TerminalSession session) => AgentCatalog.Find(session.Agent) ?? AgentCatalog.Claude;

    /// The agents of the environment for the plus: its own first.
    private IReadOnlyList<AgentDescription> AgentsHere() =>
        Environment() is { } environment
            ? [.. environment.Agents.Select(AgentCatalog.Find).OfType<AgentDescription>().OrderByDescending(agent => agent.Id == environment.DefaultAgent)]
            : [AgentCatalog.Claude];

    /// "Start again": the session tries once more, with Claude Code found or the folder back.
    private void RetryStart()
    {
        if (_model.Session(_sessions) is { } session)
        {
            _problems.Remove(session.Id);
            Draw();
        }
    }

    /// Whether the agent saved the conversation, in any of the folders it keeps them in
    /// (AgentDescription.Saved): the folder of the session may have moved since, and a long name gets
    /// a tail of the agent's own. Only names are looked at.
    private static bool ConversationOnDisk(AgentDescription agent, string config, string id)
    {
        if (id.Length == 0)
        {
            return false;
        }

        try
        {
            var parts = agent.Saved.Replace("{conversation}", id, StringComparison.Ordinal).Split('/');
            IEnumerable<string> folders = [config];
            foreach (var part in parts[..^1])
            {
                folders = folders.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateDirectories(folder, part));
            }

            return folders.Where(Directory.Exists).Any(folder => Directory.EnumerateFiles(folder, parts[^1]).Any());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Unsure: resuming is what a started session did before.
            return true;
        }
    }

    private PtyLaunch? Launch(TerminalSession session)
    {
        if (_settings.Environments.FirstOrDefault(one => one.Name == session.Environment) is not { } environment)
        {
            return null;
        }

        var home = ThisComputer.Home;
        var config = environment.ConfigDirectories.FirstOrDefault() ?? ClaudeConfigFolder.Resolve(null, home);
        var folder = Directory.Exists(session.Folder) ? session.Folder : home;
        var inherited = System.Environment.GetEnvironmentVariables().Keys.Cast<string>().ToList();

        if (session.Kind == SessionKind.Shell)
        {
            var plan = AgentLaunchPlan.ForShell(config, home, inherited);
            var shell = _shellFound = ShellLaunch.Find();
            return new PtyLaunch(shell.CommandLine, folder, Variables(plan));
        }

        // Claude Code keeps its account in the folder of the environment; the others in their own.
        var agent = AgentOf(session);
        var account = config;
        if (agent.Account is not null)
        {
            if (environment.AgentFolders.GetValueOrDefault(agent.Id) is not { } own)
            {
                return null;
            }

            config = own;
        }

        if ((agent.Account is null ? ClaudeLauncher.FindClaude() : AgentSignIn.Find(agent)) is not { } program)
        {
            return null;
        }

        // After /clear the session goes on in a new conversation. One that was never saved is not
        // there to come back to, so the session keeps the one it has.
        var conversation = TerminalEvents.LastConversation(session.Id);
        conversation = conversation.Length > 0 ? conversation : session.Conversation;
        if (conversation.Length > 0 && !ConversationOnDisk(agent, config, conversation))
        {
            conversation = "";
        }

        var request = new LaunchRequest(
            config, home, environment.Name, session.Id, session.Started, TerminalEvents.HooksFile(),
            session.Started && ConversationOnDisk(agent, config, agent.ConversationOf(session.Id, conversation)),
            conversation,
            ThisComputer.Folders.PicturesFolder(session.Id),
            _firstPrompts.Remove(session.Id, out var prompt) ? prompt : "",
            _planning.Remove(session.Id),
            BridgePath.Current() ?? "",
            account,
            environment.OfficeFolder is not null,
            AgentSandbox.Works(agent, config));
        var hooks = AgentLaunchPlan.HooksArguments(agent, request);
        AskHooks(session.Id, config, AgentLaunchPlan.HooksText(agent, request), () => AgentHooks.Trusted(agent, config, folder, hooks));
        var agentPlan = AgentLaunchPlan.For(agent, request, inherited);
        var voice = ((System.Windows.Media.SolidColorBrush)Tokens.Brush("VoiceInk")).Color;
        return new PtyLaunch(CommandLine(program, agentPlan.Arguments), folder, Variables(agentPlan))
        {
            Tint = environment.Persona ? new VoiceTint(voice.R, voice.G, voice.B) : null,
        };
    }
}
