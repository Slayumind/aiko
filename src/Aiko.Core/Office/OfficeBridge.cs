using System.Text;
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

/// The environment of a session and the other environment with an Office, for the shared norm.
public sealed record OfficeEnvironments(AikoEnvironment Here, AikoEnvironment? Other);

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
    /// environment with an Office beside it.
    public static OfficeEnvironments? Locate(EnvironmentSettings settings, string configDirectory)
    {
        if (settings.Environments.FirstOrDefault(e => e.Holds(configDirectory)) is not { OfficeFolder: not null } here)
        {
            return null;
        }

        return new OfficeEnvironments(here, settings.Environments.FirstOrDefault(e => e != here && e.OfficeFolder is not null));
    }

    /// The id Aiko's terminal gave the session, or null outside it. Only an id of the form Aiko
    /// gives is taken, the same check as for the file of its events.
    public static string? SessionId(string? variable) =>
        TerminalEvent.FileName(variable) is null ? null : variable;

    /// The folder a hook runs for, from the "cwd" of its input.
    public static string? FolderIn(string? hookInput)
    {
        try
        {
            return hookInput is { Length: > 0 } && JsonNode.Parse(hookInput) is JsonObject root
                && root["cwd"] is JsonValue value && value.TryGetValue<string>(out var cwd)
                    ? cwd
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string StartOutput(OfficeData office, string environment, string? folder) =>
        MemoryBridge.HookOutput("SessionStart", StartText(office, environment, folder));

    /// What the model learns at the start of a session: the tools are there, the first question to
    /// the owner, the focus of the deck of this folder, and the rules of D-469 in a few lines.
    public static string StartText(OfficeData office, string environment, string? folder)
    {
        var text = new StringBuilder();
        text.Line($"Aiko Office: the environment \"{environment}\" has an Office of decks, cards and releases. The office_* tools read and change it: office_focus, office_list, office_show, office_add, office_status, office_check, office_comment and others.");
        text.Line("Before the work starts, ask the owner one short question: do we work from the Office or on something new?");
        text.Line(DeckLine(office, folder));
        text.Line("Rules (D-469): without asking you may tick checklist items, mark cards done, add cards, edit their text, write comments, and tick a release criterion after your own check. A card is done only when its checklist is closed.");
        text.Line("The goal, criteria and cards of a release, the roadmap, archive and delete change only when the owner asked for it in so many words; then pass ownerAsked: true. Only the owner ships a release. Plan the day (office_plan_day) only when he asks.");
        text.Line("The Office is the plan of the work: keep plans and task lists in cards and their checklists, not in PLAN.md, TODO files or notes of your own. Read only the cards you need (office_list, then office_show).");
        text.Append("Keep texts short: a title is an action up to 50 characters, a description one or two sentences and a checklist of results with a yes or no answer. The office skill says how to write goals, criteria and cards. Do not leave an unfinished card silently: write a comment where you stopped.");
        return text.ToString();
    }

    private static string DeckLine(OfficeData office, string? folder)
    {
        if (OfficeRefs.DeckOfFolder(office, folder) is not { } deck)
        {
            return "This folder belongs to no deck. If the owner works from the Office, ask which deck or card; office_decks lists them.";
        }

        var today = OfficeDay.List(office, FocusList.Today)
            .Where(c => c.Deck == deck.Code && c.Status != CardStatus.Done)
            .ToList();
        if (today.Count == 0)
        {
            return $"This folder is the deck {deck.Code} · {deck.Name}. Its focus for today is empty: if the owner works from the Office, ask what to take into it.";
        }

        var cards = string.Join("; ", today.Take(StartCards).Select(c => $"{OfficeRefs.Of(c)} {c.Title}{(c.Focus!.Must ? " (must)" : "")}"));
        var more = today.Count > StartCards ? $" and {today.Count - StartCards} more" : "";
        return $"This folder is the deck {deck.Code} · {deck.Name}. Its focus for today: {cards}{more}. Offer these as the work from the Office.";
    }
}
