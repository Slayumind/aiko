namespace Aiko.Core.Terminal;

/// One environment variable of the program the terminal starts. A null value means the variable
/// is removed, not set to an empty string.
public sealed record VariableChange(string Name, string? Value);

/// What the terminal needs to know to start an agent for one session. HooksFile holds the
/// settings with the hook of the terminal (TerminalHooks); empty when it could not be written.
/// PicturesFolder is where the editor keeps the pictures of this session; empty for none.
/// ConversationId is the conversation to come back to when /clear replaced the first one; empty
/// for the id of the session. OnDisk: the file of the conversation is there. Claude Code writes it only after the first message, so a
/// session that started and stopped before one has nothing to resume. FirstPrompt is the first
/// message of a new conversation, such as "plan the day" from the Office; empty for none.
/// Planning: a new conversation starts in the plan mode of Claude Code, as a session of a card or a
/// release opened from the Office does: the agent reads first and changes after the owner's ok.
/// BridgePath is the program the hooks run; empty when it was not found. Account is the folder of
/// Claude Code of the environment, by which the bridge knows the environment for every agent. Office:
/// the environment has its Office. Sandbox: the trial of the description ended well (SandboxTry).
/// Persona: the environment has Aiko on, and with her the memory.
public sealed record LaunchRequest(
    string ConfigDirectory,
    string UserProfile,
    string EnvironmentName,
    string SessionId,
    bool Started,
    string HooksFile = "",
    bool OnDisk = true,
    string ConversationId = "",
    string PicturesFolder = "",
    string FirstPrompt = "",
    bool Planning = false,
    string BridgePath = "",
    string Account = "",
    bool Office = false,
    bool Sandbox = false,
    bool Persona = false);

/// How the terminal starts a program in a real terminal (D-349, D-360): the arguments of an agent
/// and what changes in the environment of the process. The agent chooses its own mode and model, so
/// little more than the conversation is passed. How the arguments are called is in the description
/// of the agent.
public sealed record AgentLaunchPlan(IReadOnlyList<string> Arguments, IReadOnlyList<VariableChange> Variables)
{
    /// Every variable of Aiko begins with this.
    private const string AikoPrefix = "AIKO_";

    /// inheritedVariables are the names in the environment of Aiko itself.
    public static AgentLaunchPlan For(AgentDescription agent, LaunchRequest request, IEnumerable<string> inheritedVariables)
    {
        var variables = Environment(agent, request.ConfigDirectory, request.UserProfile, inheritedVariables);

        // The session start hook reads these two. "terminal" keeps its reminder quiet: the session
        // was started in the folder and the environment the person chose.
        variables.Add(new VariableChange(SessionReminder.EnvironmentVariable, request.EnvironmentName));
        variables.Add(new VariableChange(SessionReminder.LaunchVariable, SessionReminder.LaunchedByTerminal));

        // The hook of the terminal writes to the file of this session, whatever id the agent uses.
        variables.Add(new VariableChange(TerminalEvent.SessionVariable, request.SessionId));

        return new AgentLaunchPlan(ArgumentsOf(agent, request), Settled(variables));
    }

    /// The parts of the description that hold for this start, in its order.
    private static List<string> ArgumentsOf(AgentDescription agent, LaunchRequest request)
    {
        // Claude Code gets the id from Aiko before the first turn, so it is known even when the
        // agent never answers. After that the same id brings the conversation back, once it is saved.
        var conversation = agent.ConversationOf(request.SessionId, request.ConversationId);
        var back = request.Started && request.OnDisk && conversation.Length > 0;

        bool Holds(ArgumentMoment when) => when switch
        {
            ArgumentMoment.New => !back,
            ArgumentMoment.Back => back,

            ArgumentMoment.Sandbox => request.Sandbox,
            ArgumentMoment.Aiko => request.BridgePath.Length > 0,
            ArgumentMoment.Office => request.BridgePath.Length > 0 && request.Office,
            ArgumentMoment.Memory => request.BridgePath.Length > 0 && request.Persona,

            // The hook of the terminal tells the row what the session does, in every environment,
            // with the personality or without it.
            ArgumentMoment.Hooks => request.HooksFile.Length > 0,

            // A picture pasted into the editor lies outside the project. The session may read its
            // own pictures without a question; an added folder would ask at every start (D-451).
            ArgumentMoment.Pictures => request.PicturesFolder.Length > 0,

            // Only a new conversation starts in the plan mode: one that comes back keeps the mode
            // it had, and it has had its first message already.
            ArgumentMoment.Planning => !back && request.Planning,
            ArgumentMoment.Prompt => !back && request.FirstPrompt.Length > 0,
            _ => false,
        };

        // A path inside the text of a setting; in the text of a command it may need quotes.
        string Told(string argument) => argument
            .Replace("{bridge}", Program(request.BridgePath), StringComparison.Ordinal)
            .Replace("{account}", Quoted(request.Account), StringComparison.Ordinal)
            .Replace("{bridgePath}", request.BridgePath, StringComparison.Ordinal)
            .Replace("{accountPath}", request.Account, StringComparison.Ordinal);

        // Only a whole argument is replaced, so a message of the person is never read as a name.
        string Filled(string argument) => argument switch
        {
            "{conversation}" => conversation,
            "{hooks}" => request.HooksFile,
            "{picturesRule}" => TerminalHooks.PicturesRule(request.PicturesFolder),
            "{prompt}" => request.FirstPrompt,
            _ => argument,
        };

        return [.. agent.Arguments.Where(part => Holds(part.When)).SelectMany(part =>
            part.Add.Select(word => part.When is ArgumentMoment.Aiko or ArgumentMoment.Office or ArgumentMoment.Memory ? Told(word) : Filled(word)))];
    }

    /// A program in the text of a command. Codex runs it in PowerShell, where a path in quotes is only
    /// a text until & calls it: without & no hook ran, the guard too, when a folder had a space.
    private static string Program(string path) => Quoted(path) is var word && word == path ? path : "& " + word;

    /// A path in the text of a command for PowerShell. A plain path keeps its text: another text asks
    /// the person to review the hooks again.
    private static string Quoted(string path) =>
        path.All(c => char.IsLetterOrDigit(c) || @"\/:._-~".Contains(c))
            ? path
            : $"\"{path.Replace("`", "``", StringComparison.Ordinal).Replace("$", "`$", StringComparison.Ordinal)}\"";

    /// What the person reviews when the agent asks about the hooks of Aiko: the same text is the same
    /// review. Empty for an agent that asks nothing, and without the bridge.
    public static string HooksText(AgentDescription agent, LaunchRequest request) => string.Join("\n", HooksArguments(agent, request));

    /// The arguments that bring the hooks alone, to ask the agent about them.
    public static IReadOnlyList<string> HooksArguments(AgentDescription agent, LaunchRequest request) =>
        agent.ReviewsHooks && request.BridgePath.Length > 0
            ? ArgumentsOf(agent with { Arguments = [.. agent.Arguments.Where(part => part.When == ArgumentMoment.Aiko)] }, request)
            : [];

    /// One line for a program of Windows: an argument with a space or a quote stands in quotes, and a
    /// quote inside it gets a backslash, as the C runtime reads a command line.
    public static string WindowsLine(string program, IReadOnlyList<string> arguments)
    {
        static string Word(string argument)
        {
            if (argument.Length > 0 && !argument.Any(c => char.IsWhiteSpace(c) || c == '"'))
            {
                return argument;
            }

            var word = new System.Text.StringBuilder("\"");
            var slashes = 0;
            foreach (var c in argument)
            {
                if (c == '\\')
                {
                    slashes++;
                    continue;
                }

                // Backslashes mean themselves unless a quote comes after them.
                word.Append('\\', c == '"' ? slashes * 2 + 1 : slashes).Append(c);
                slashes = 0;
            }

            return word.Append('\\', slashes * 2).Append('"').ToString();
        }

        return string.Join(' ', [$"\"{program}\"", .. arguments.Select(Word)]);
    }

    /// A shell of a session (D-350): the environment of the session, so a claude typed in it runs
    /// in the same environment, without the variables of the session start hook.
    public static AgentLaunchPlan ForShell(string configDirectory, string userProfile, IEnumerable<string> inheritedVariables) =>
        new([], Settled(Environment(AgentCatalog.Claude, configDirectory, userProfile, inheritedVariables)));

    /// One change per name: a leftover that the plan sets again is not removed first, so the list
    /// can go straight into a dictionary of the environment (names do not care for case on Windows).
    private static List<VariableChange> Settled(List<VariableChange> variables) =>
        [.. variables.Where((change, at) => !variables.Skip(at + 1).Any(later => later.Name.Equals(change.Name, StringComparison.OrdinalIgnoreCase)))];

    private static List<VariableChange> Environment(
        AgentDescription agent, string configDirectory, string userProfile, IEnumerable<string> inheritedVariables)
    {
        // Aiko may itself be started from a session of any agent, and what that session left would
        // tie the new one to it. The person's own settings, such as CLAUDE_CODE_GIT_BASH_PATH, are
        // not in the descriptions and stay.
        List<VariableChange> variables = [.. inheritedVariables
            .Where(name => name.StartsWith(AikoPrefix, StringComparison.OrdinalIgnoreCase)
                || agent.Leaves(name)
                || AgentCatalog.All.Any(known => known.Leaves(name)))
            .Select(name => new VariableChange(name, null))];

        // Environment 1 runs without the variable, like a plain claude and the VS Code panel (D-156).
        if (!ClaudeConfigFolder.IsDefault(configDirectory, userProfile, agent.ConfigFolder))
        {
            variables.Add(new VariableChange(agent.ConfigVariable, configDirectory));
        }

        return variables;
    }
}
