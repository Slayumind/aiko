using System.Text.Json;
using System.Text.Json.Nodes;
using Aiko.Core.Terminal;

namespace Aiko.Core.Office;

/// The two jobs the bridge does for the Office.
public enum OfficeBridgeMode
{
    /// The MCP server with the Office tools. It runs as long as the session.
    Serve,

    /// SessionStart hook: the few lines that tell the model about the Office (D-468).
    SessionStart,
}

/// The environment of a session and the other environments with an Office, for the shared norm.
public sealed record OfficeEnvironments(AikoEnvironment Here, IReadOnlyList<AikoEnvironment> Others);

/// Every decision the bridge makes for the Office. The bridge itself reads stdin, the environment
/// variables and the files, calls one function here and does what comes back.
public static class OfficeBridge
{
    public const string ServeArgument = "--office-serve";

    public const string StartArgument = "--office-start";

    /// Points the bridge at another environments file, for a manual run against a copy of an
    /// Office. Aiko never sets it, and its terminal takes every AIKO_ variable out of a session.
    public const string EnvironmentsFileVariable = "AIKO_TRY_ENVIRONMENTS";

    /// How many cards of the deck's Today the start of a session names.
    public const int StartCards = 5;

    public static OfficeBridgeMode? ModeFor(IReadOnlyList<string> args) =>
        args.Count >= 1
            ? args[0] switch
            {
                ServeArgument => OfficeBridgeMode.Serve,
                StartArgument => OfficeBridgeMode.SessionStart,
                _ => null,
            }
            : null;

    public static string ArgumentFor(OfficeBridgeMode mode) => mode == OfficeBridgeMode.Serve ? ServeArgument : StartArgument;

    /// The Claude Code folder the plugin was built for, written after the mode. The plugin is built
    /// for each environment, so the folder in its arguments is sure; whether Claude Code passes
    /// CLAUDE_CONFIG_DIR on to a server of a plugin is not. Null for an older plugin without it.
    public static string? ConfigDirectoryFrom(IReadOnlyList<string> args) =>
        args.Count >= 2 && ModeFor(args) is not null && !string.IsNullOrWhiteSpace(args[1]) ? args[1] : null;

    /// The environment whose Claude Code folder this is, if it has an Office, and the other
    /// environments with an Office beside it (OfficeFolders.Others).
    public static OfficeEnvironments? Locate(EnvironmentSettings settings, string configDirectory)
    {
        if (settings.Environments.FirstOrDefault(e => e.Holds(configDirectory)) is not { OfficeFolder: not null } here)
        {
            return null;
        }

        return new OfficeEnvironments(here, OfficeFolders.Others(settings, here));
    }

    /// The id Aiko's terminal gave the session, or null outside it. Only an id of the form Aiko
    /// gives is taken, the same check as for the file of its events.
    public static string? SessionId(string? variable) =>
        TerminalEvent.FileName(variable) is null ? null : variable;

    /// The folder a hook runs for, from the "cwd" of its input.
    public static string? FolderIn(string? hookInput) => TextIn(hookInput, "cwd");

    /// Why a session started, from the "source" of the input of its start hook: "startup",
    /// "resume", "clear" or "compact".
    public static string? SourceIn(string? hookInput) => TextIn(hookInput, "source");

    /// What the start hook knows: its input and the variable Aiko's terminal sets for the session.
    public static OfficeStart StartFrom(string environment, string? hookInput, string? sessionVariable, string? officeFolder = null) =>
        new(environment, FolderIn(hookInput), SourceIn(hookInput), SessionId(sessionVariable), officeFolder);

    public static string StartOutput(OfficeData office, OfficeStart start) =>
        MemoryBridge.HookOutput("SessionStart", StartText(office, start));

    /// The start of a session while office.json or archive.json is spoiled: the agent learns that,
    /// and not an empty Office.
    public static string SpoiledStartOutput(string file) =>
        MemoryBridge.HookOutput("SessionStart", OfficeServer.SpoiledText(file));

    /// What the model learns at the start of a session: the tools are there, the first question to
    /// the owner, the focus of the deck of this folder, the work of a linked session and the rules
    /// of D-469 in a few lines (OfficeStartText).
    public static string StartText(OfficeData office, OfficeStart start) => OfficeStartText.Write(office, start);

    private static string? TextIn(string? hookInput, string key)
    {
        try
        {
            return hookInput is { Length: > 0 } && JsonNode.Parse(hookInput) is JsonObject root
                && root[key] is JsonValue value && value.TryGetValue<string>(out var text)
                    ? text
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
