namespace Aiko.Core.Office;

/// What the Office server needs for one line. Book is the Office of the environment of the session
/// as the disk holds it now. Other reads the Office of the other environment, only when a tool
/// needs it (the day plan and the shared norm). Session is the id Aiko's terminal gave the session,
/// null outside it. Folder is where the session runs.
public sealed record OfficeServerInput(
    OfficeBook Book,
    DateTimeOffset Now,
    string Version,
    string Environment,
    string? Session = null,
    string? Folder = null,
    Func<DayPlanOffice?>? Other = null)
{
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
                    McpWire.ToolResult(id, outcome.Text, outcome.IsError),
                    outcome.Book,
                    !ReferenceEquals(outcome.Book, input.Book));
            default:
                return Unchanged(input, McpWire.Error(id, McpWire.MethodNotFound, "Method not found"));
        }
    }

    /// Only a tool call reads the Office. The bridge answers the rest without touching the disk,
    /// so a session starts even when the Office folder is not there yet.
    public static bool ReadsOffice(string line) => McpWire.Parse(line) is { Id: not null, Method: "tools/call" };

    /// The answer to a tool call whose change could not be written: the model must not read
    /// "done" for a change that is not in the file.
    public static string? WriteFailedReply(string line) => McpWire.ToolFailure(line, WriteFailed);

    /// The answer to a tool call in an environment Aiko does not know or without an Office folder.
    public static string? NoOfficeReply(string line) =>
        McpWire.ToolFailure(line, "This session runs in a Claude Code folder that is not an Aiko environment with an Office. Open Aiko once, or start the session from Aiko.");

    private static OfficeServerReply Unchanged(OfficeServerInput input, string? line) => new(line, input.Book, Changed: false);
}
