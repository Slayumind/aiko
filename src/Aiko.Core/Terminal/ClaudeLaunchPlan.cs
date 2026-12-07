namespace Aiko.Core.Terminal;

/// One environment variable of the program the terminal starts. A null value means the variable
/// is removed, not set to an empty string.
public sealed record VariableChange(string Name, string? Value);

/// What the terminal needs to know to start Claude Code for one session. HooksFile holds the
/// settings with the hook of the terminal (TerminalHooks); empty when it could not be written.
/// PicturesFolder is where the editor keeps the pictures of this session; empty for none.
/// ConversationId is the conversation to come back to when /clear replaced the first one; empty
/// for the id of the session. OnDisk: the file of the conversation is there. Claude Code writes it only after the first message, so a
/// session that started and stopped before one has nothing to resume. FirstPrompt is the first
/// message of a new conversation, such as "plan the day" from the Office; empty for none.
/// Planning: a new conversation starts in the plan mode of Claude Code, as a session of a card or a
/// release opened from the Office does: the agent reads first and changes after the owner's ok.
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
    bool Planning = false);

/// How the terminal starts a program in a real terminal (D-349, D-360): the arguments of Claude
/// Code and what changes in the environment of the process. Claude Code chooses its own mode and
/// model, so only the id of the conversation is passed.
public sealed record ClaudeLaunchPlan(IReadOnlyList<string> Arguments, IReadOnlyList<VariableChange> Variables)
{
    public const string ConfigVariableName = "CLAUDE_CONFIG_DIR";

    /// inheritedVariables are the names in the environment of Aiko itself.
    public static ClaudeLaunchPlan For(LaunchRequest request, IEnumerable<string> inheritedVariables)
    {
        // A conversation gets its id from Aiko before the first turn, so the id is known even when
        // Claude Code never answers. After that the same id brings the conversation back, once
        // Claude Code has saved it.
        var conversation = request.ConversationId.Length > 0 ? request.ConversationId : request.SessionId;
        List<string> arguments = [request.Started && request.OnDisk ? "--resume" : "--session-id", conversation];

        // The hook of the terminal tells the row what the session does, in every environment, with
        // the personality or without it.
        if (request.HooksFile.Length > 0)
        {
            arguments.AddRange(["--settings", request.HooksFile]);
        }

        // A picture pasted into the editor lies outside the project. The session may read its own
        // pictures without a question; an added folder would ask at every start (D-451).
        if (request.PicturesFolder.Length > 0)
        {
            arguments.AddRange(["--allowedTools", TerminalHooks.PicturesRule(request.PicturesFolder)]);
        }

        // Only a new conversation starts in the plan mode: one that comes back keeps the mode it had.
        if (request.Planning && arguments[0] == "--session-id")
        {
            arguments.AddRange(["--permission-mode", "plan"]);
        }

        // The first message goes last, as the prompt of Claude Code, after "--": --allowedTools takes
        // any number of rules, and without the end of the options the prompt would be read as one
        // more rule. A conversation that comes back has had its first message already.
        if (request.FirstPrompt.Length > 0 && arguments[0] == "--session-id")
        {
            arguments.AddRange(["--", request.FirstPrompt]);
        }

        var variables = Environment(request.ConfigDirectory, request.UserProfile, inheritedVariables);

        // The session start hook reads these two. "terminal" keeps its reminder quiet: the session
        // was started in the folder and the environment the person chose.
        variables.Add(new VariableChange(SessionReminder.EnvironmentVariable, request.EnvironmentName));
        variables.Add(new VariableChange(SessionReminder.LaunchVariable, SessionReminder.LaunchedByTerminal));

        // The hook of the terminal writes to the file of this session, whatever id Claude Code uses.
        variables.Add(new VariableChange(TerminalEvent.SessionVariable, request.SessionId));

        return new ClaudeLaunchPlan(arguments, Settled(variables));
    }

    /// A shell of a session (D-350): the environment of the session, so a claude typed in it runs
    /// in the same environment, without the variables of the session start hook.
    public static ClaudeLaunchPlan ForShell(string configDirectory, string userProfile, IEnumerable<string> inheritedVariables) =>
        new([], Settled(Environment(configDirectory, userProfile, inheritedVariables)));

    /// One change per name: a leftover that the plan sets again is not removed first, so the list
    /// can go straight into a dictionary of the environment (names do not care for case on Windows).
    private static List<VariableChange> Settled(List<VariableChange> variables) =>
        [.. variables.Where((change, at) => !variables.Skip(at + 1).Any(later => later.Name.Equals(change.Name, StringComparison.OrdinalIgnoreCase)))];

    private static List<VariableChange> Environment(string configDirectory, string userProfile, IEnumerable<string> inheritedVariables)
    {
        var variables = Leftovers(inheritedVariables);

        // Environment 1 runs without the variable, like a plain claude and the VS Code panel (D-156).
        if (!ClaudeConfigFolder.IsDefault(configDirectory, userProfile))
        {
            variables.Add(new VariableChange(ConfigVariableName, configDirectory));
        }

        return variables;
    }

    private static List<VariableChange> Leftovers(IEnumerable<string> inheritedVariables) =>
        [.. inheritedVariables.Where(IsLeftover).Select(name => new VariableChange(name, null))];

    /// What a session of Claude Code leaves for its children (seen in 2.1.312, RESEARCH). Aiko may
    /// itself be started from a session, and these would tie the new one to it. The person's own
    /// settings of Claude Code, such as CLAUDE_CODE_GIT_BASH_PATH, are not among them and stay.
    private static readonly string[] SessionVariables =
    [
        "CLAUDECODE", "CLAUDE_PID", "CLAUDE_EFFORT", ConfigVariableName,
        "CLAUDE_CODE_ENTRYPOINT", "CLAUDE_CODE_CHILD_SESSION", "CLAUDE_CODE_EXECPATH", "CLAUDE_CODE_SSE_PORT",
    ];

    private static readonly string[] SessionPrefixes = ["CLAUDE_CODE_SESSION_", "CLAUDE_CODE_MESSAGING_", "AIKO_"];

    /// What another Claude Code or another Aiko left in the environment.
    private static bool IsLeftover(string name) =>
        SessionVariables.Any(variable => name.Equals(variable, StringComparison.OrdinalIgnoreCase))
        || SessionPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
