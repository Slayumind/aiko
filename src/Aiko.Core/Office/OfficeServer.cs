namespace Aiko.Core.Office;

/// What the Office server needs for one line. Book is the Office of the environment of the session
/// as the disk holds it now. Others reads the Offices of the other environments, only when a tool
/// needs them (the day plan and the shared norm). Session is the id Aiko's terminal gave the session,
/// null outside it. Folder is where the session runs.
public sealed record OfficeServerInput(
    OfficeBook Book,
    DateTimeOffset Now,
    string Version,
    string Environment,
    string? Session = null,
    string? Folder = null,
    Func<IReadOnlyList<DayPlanOffice>>? Others = null)
{
    /// The environment of the session, when the call went to another one: its answer says where.
    public string? Here { get; init; }

    public DateOnly Today => DateOnly.FromDateTime(Now.DateTime);
}

/// The line to print back, or null for a notification, and the Office after it. Changed is true
/// when the files must be written.
public sealed record OfficeServerReply(string? Line, OfficeBook Book, bool Changed);

/// The Office tools as an MCP server "aiko-office", one JSON-RPC message per line (D-469).
///
/// Nothing here reads stdin, a file or a clock: the bridge reads the Office under its lock, calls
/// Answer and writes what comes back. Every rule lives in the Office core functions, so the agent
/// meets the same rules as the window.
public static class OfficeServer
{
    public const string Name = "aiko-office";

    public const string WriteFailed = "Aiko could not write the Office files. Nothing was changed.";

    public static OfficeServerReply Answer(string line, OfficeServerInput input)
    {
        if (McpWire.Parse(line) is not { } request)
        {
            return Unchanged(input, McpWire.ParseErrorLine());
        }

        // A message without an id is a notification: the protocol forbids an answer.
        if (request.Id is not { } id)
        {
            return Unchanged(input, null);
        }

        switch (request.Method)
        {
            case "initialize":
                return Unchanged(input, McpWire.Result(id, w => McpWire.WriteHello(w, request.Params, Name, input.Version)));
            case "ping":
                return Unchanged(input, McpWire.Result(id, _ => { }));
            case "tools/list":
                return Unchanged(input, McpWire.Result(id, w => McpWire.WriteTools(w, OfficeToolList.All)));
            case "tools/call":
                var outcome = OfficeTools.Call(McpWire.Text(request.Params, "name"), McpWire.Arguments(request.Params), input);
                return new OfficeServerReply(
                    McpWire.ToolResult(id, OfficeRoute.Labelled(outcome.Text, input.Environment, input.Here ?? input.Environment), outcome.IsError),
                    outcome.Book,
                    !ReferenceEquals(outcome.Book, input.Book));
            default:
                return Unchanged(input, McpWire.Error(id, McpWire.MethodNotFound, "Method not found"));
        }
    }

    /// The environment a tool call works in (OfficeRoute.Target, D-563). Any other message stays
    /// in the environment of the session.
    public static string TargetOf(string line, IReadOnlyList<OfficeRouteEnvironment> environments, string here) =>
        McpWire.Parse(line) is { Method: "tools/call" } request
            ? OfficeRoute.Target(McpWire.Text(request.Params, "name"), McpWire.Arguments(request.Params), environments, here)
            : here;

    /// The answer to a call whose number is in more than one environment (OfficeRoute.Choices): it
    /// names them and asks for one. Null when the call goes to one place.
    public static string? AskWhere(string line, IReadOnlyList<OfficeRouteEnvironment> environments, string here) =>
        McpWire.Parse(line) is { Id: { } id, Method: "tools/call" } request
        && OfficeRoute.Choices(McpWire.Text(request.Params, "name"), McpWire.Arguments(request.Params), environments, here) is { Count: > 1 } choices
            ? McpWire.ToolResult(id, OfficeRoute.AskWords(choices), true)
            : null;

    /// A tool call that answers from every environment (OfficeRoute.Spans).
    public static bool Spans(string line) =>
        McpWire.Parse(line) is { Id: not null, Method: "tools/call" } request
        && OfficeRoute.Spans(McpWire.Text(request.Params, "name"), McpWire.Arguments(request.Params));

    /// The answer of a call that spans: the same tool on the Office of each environment, the
    /// answers joined under their names. These tools only read, so nothing is written.
    public static string? AnswerAcross(string line, IReadOnlyList<OfficeServerInput> inputs)
    {
        if (McpWire.Parse(line) is not { Id: { } id } request)
        {
            return null;
        }

        var tool = McpWire.Text(request.Params, "name");
        var arguments = McpWire.Arguments(request.Params);
        var answers = inputs
            .Select(input => OfficeTools.Call(tool, arguments, input))
            .Zip(inputs, (outcome, input) => (input.Environment, outcome.Text, outcome.IsError))
            .ToList();
        var (text, isError) = OfficeRoute.Join(answers);
        return McpWire.ToolResult(id, text, isError);
    }

    /// The environment a deck moves to, when the line is a call of office_deck_move; else null.
    /// Such a call changes two Offices, so the bridge reads both and calls AnswerMove.
    public static string? MoveTarget(string line) =>
        McpWire.Parse(line) is { Id: not null, Method: "tools/call" } request
        && McpWire.Text(request.Params, "name") == OfficeToolList.DeckMove
            ? McpWire.Text(McpWire.Arguments(request.Params), "to")?.Trim() ?? ""
            : null;

    /// The environment that has the deck a move names, or null when none has it.
    public static string? MoveSource(string line, IReadOnlyList<OfficeRouteEnvironment> environments) =>
        McpWire.Parse(line) is { Method: "tools/call" } request && McpWire.Text(McpWire.Arguments(request.Params), "deck")?.Trim() is { Length: > 0 } code
            ? environments.FirstOrDefault(environment => environment.Decks.Contains(code, StringComparer.OrdinalIgnoreCase))?.Name
            : null;

    /// The answer of office_deck_move from the Office the deck is in to the Office of the
    /// environment named To, and both Offices after it.
    public static (string? Line, OfficeBook From, OfficeBook To) AnswerMove(string line, OfficeBook from, string fromName, OfficeBook to, string toName)
    {
        if (McpWire.Parse(line) is not { Id: { } id } request)
        {
            return (null, from, to);
        }

        var args = new OfficeArgs(McpWire.Arguments(request.Params));
        var code = args.Text("deck")?.Trim() ?? "";
        if (string.Equals(fromName, toName, StringComparison.OrdinalIgnoreCase))
        {
            return (McpWire.ToolResult(id, $"Deck {code} is already in the environment {toName}.", true), from, to);
        }

        var result = OfficeDeckMove.Move(from, to, code, args.Actor);
        if (!result.Done)
        {
            var what = result.Refusal == OfficeRefusal.CodeTaken ? $"deck {code} in the environment {toName}" : "deck " + code;
            return (McpWire.ToolResult(id, OfficeWords.Refusal(result.Refusal!.Value, what: what), true), from, to);
        }

        var deck = result.To.Office.FindDeck(code)!;
        var text = new System.Text.StringBuilder($"Moved deck {deck.Code} · {deck.Name} from {fromName} to {toName}. Cards: {result.Cards.Count}, releases: {result.Releases.Count}.");
        if (result.Cards.Count > 0)
        {
            text.Append("\nNew card numbers: " + string.Join(", ", result.Cards.Select(x => $"{deck.Code}-{x.Key} → {deck.Code}-{x.Value}")) + ".");
        }

        if (result.Releases.Count > 0)
        {
            text.Append("\nNew release numbers: " + string.Join(", ", result.Releases.Select(x => $"#{x.Key} → #{x.Value}")) + ".");
        }

        return (McpWire.ToolResult(id, text.ToString(), false), result.From, result.To);
    }

    /// Only a tool call reads the Office. The bridge answers the rest without touching the disk,
    /// so a session starts even when the Office folder is not there yet.
    public static bool ReadsOffice(string line) => McpWire.Parse(line) is { Id: not null, Method: "tools/call" };

    /// The answer to a tool call whose change could not be written: the model must not read
    /// "done" for a change that is not in the file.
    public static string? WriteFailedReply(string line) => McpWire.ToolFailure(line, WriteFailed);

    /// The answer to a tool call that failed in a way nobody foresaw: the server goes on with the
    /// next call.
    public static string? FailedReply(string line) =>
        McpWire.ToolFailure(line, "Aiko could not answer this call. Nothing was changed. Try again, or tell the owner if it fails again.");

    /// The answer to a tool call while an Office file could not be read as an Office. The file is
    /// kept as it is, so the agent neither reads an empty Office nor writes one over it.
    public static string? SpoiledReply(string line, string file, string? environment = null) =>
        McpWire.ToolFailure(line, SpoiledText(file, environment));

    /// The words of a spoiled file, for a tool call and for the start of a session.
    public static string SpoiledText(string file, string? environment = null) =>
        $"Aiko could not read {file} of {(environment is null ? "this environment" : "the environment " + environment)}: the file is spoiled. It is kept as it is and nothing was changed. Tell the owner: he can fix the file or bring back a daily copy in the Office settings of Aiko.";

    /// The answer to a tool call whose change was written into one file and not into the other.
    public static string? PartlyWrittenReply(string line, string written, string notWritten) =>
        McpWire.ToolFailure(line, $"Aiko wrote {written} but could not write {notWritten}. The cards that moved may be in both files now. Read the cards again before the next change.");

    /// The answer to a deck move to an environment without an Office, or with a name nobody knows.
    public static string? UnknownEnvironmentReply(string line) =>
        McpWire.ToolFailure(line, "No environment with an Office has this name. Name one as office_decks lists it.");

    /// The answer to a tool call in an environment Aiko does not know or without an Office folder.
    public static string? NoOfficeReply(string line) =>
        McpWire.ToolFailure(line, "This session runs in a Claude Code folder that is not an Aiko environment with an Office. Open Aiko once, or start the session from Aiko.");

    private static OfficeServerReply Unchanged(OfficeServerInput input, string? line) => new(line, input.Book, Changed: false);
}
