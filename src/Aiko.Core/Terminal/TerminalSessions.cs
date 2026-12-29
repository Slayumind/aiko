using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Aiko.Core.Series;

namespace Aiko.Core.Terminal;

/// What runs in a session: an agent, or a shell in the same folder (D-350).
public enum SessionKind
{
    Agent,
    Shell,
}

/// One session of the terminal as Aiko remembers it between runs (D-293): which conversation of
/// Claude Code it is and where it runs. Not a word of the conversation is here.
public sealed record TerminalSession(string Id, string Environment, string Folder, string Name)
{
    public SessionKind Kind { get; init; } = SessionKind.Agent;

    /// The id of the description of the agent (AgentCatalog). Nobody asks a shell for it.
    public string Agent { get; init; } = AgentCatalog.ClaudeId;

    /// Claude Code has the conversation on disk, so the next start resumes it.
    public bool Started { get; init; }

    /// A closed session is out of the list. Its id is kept, so the conversation can be found again.
    public bool Closed { get; init; }

    /// When something last happened in it, in seconds since 1970. Zero when nothing did.
    public long LastUsed { get; init; }

    /// The person gave the name: the title of Claude Code does not change it any more (D-352).
    public bool Named { get; init; }

    /// The conversation the session went on in after /clear; empty while it is the first one, whose
    /// id is the id of the session (D-453).
    public string Conversation { get; init; } = "";

    /// The conversation to come back to; empty while the agent has not told one.
    public string ResumeId => (AgentCatalog.Find(Agent) ?? AgentCatalog.Claude).ConversationOf(Id, Conversation);
}

/// The sessions of one folder, as one group of the list.
public sealed record SessionGroup(string Folder, string Name, IReadOnlyList<TerminalSession> Sessions);

/// The sessions of the terminal, in the order the person put them, the one that was open last, and
/// the one that was open last in each environment.
///
/// This is the file terminal.json. The list changes only through the methods here; each of them
/// gives a new list.
public sealed record TerminalSessions(IReadOnlyList<TerminalSession> Sessions, string? LastId)
{
    public static readonly TerminalSessions Empty = new([], null);

    /// Where the window stood when it was closed. Null until it was closed once.
    public WindowPlace? Window { get; init; }

    /// The widths the person gave the side panels by a drag of their lines, by the key of the
    /// panel (PaneWidths.Key). A panel that is not here has its default width (D-560).
    public IReadOnlyDictionary<string, double> Panes { get; init; } = new Dictionary<string, double>();

    /// The hooks that have run, by the account folder of an agent that asks the person to review them:
    /// a short hash of their text. Other text is another review (AgentLaunchPlan.HooksText).
    public IReadOnlyDictionary<string, string> Reviewed { get; init; } = new Dictionary<string, string>();

    /// Whether the person still has to let these hooks run in this folder. No text, nothing to ask.
    public bool AsksHooks(string folder, string hooks) =>
        hooks.Length > 0 && Reviewed.GetValueOrDefault(folder) != HashOf(hooks);

    /// A hook came from a session of this folder, so the person let them run.
    public TerminalSessions HooksRan(string folder, string hooks) =>
        AsksHooks(folder, hooks) ? this with { Reviewed = new Dictionary<string, string>(Reviewed) { [folder] = HashOf(hooks) } } : this;

    private static string HashOf(string text) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    /// The session that was open last in each environment, by its name: back in an environment, the
    /// window opens on it, not on the first of the list.
    public IReadOnlyDictionary<string, string> LastIn { get; init; } = new Dictionary<string, string>();

    /// The environment the window showed last, also one with no session: Aiko starts there.
    public string? Shown { get; init; }

    /// The number of the shape of the file. A newer Aiko that changes the shape writes a higher one.
    public const int SchemaVersion = 1;

    /// Sessions of a kind this version does not know, written by a newer Aiko: kept as they were,
    /// written back after the others, never started and not in the list. An older Aiko would
    /// otherwise start them as Claude Code and drop their kind with the next save.
    public IReadOnlyList<string> Kept { get; init; } = [];

    // ---- reading the list ----

    public TerminalSession? Find(string id) => Sessions.FirstOrDefault(session => session.Id == id);

    /// The sessions of an environment that are in the list, in its order.
    public IReadOnlyList<TerminalSession> Open(string environment) =>
        [.. Sessions.Where(session => !session.Closed && session.Environment == environment)];

    /// The list of an environment: a group for each folder that has a session in the list. The
    /// groups stand in the order their folders first appear in the file, closed sessions counted,
    /// so a group does not jump when its first session is closed. The pinned folder, the Office of
    /// the environment (D-496), stands first and is there even with no session in it. The bound
    /// folders of the environment stay with no session too, after the others, so a new session
    /// has a folder to start in (D-557); one with no session of its own and a group of a folder
    /// inside it leaves the list: that group is the place, and the empty name said nothing.
    /// A session started in the pinned or a bound folder under
    /// another spelling of the path (case, a slash at the end) is in that group.
    /// In a group the sessions of an agent stand together, in the order of the catalog, and the
    /// command lines come last (D-661).
    public IReadOnlyList<SessionGroup> Groups(string environment, string? pinned = null, IReadOnlyList<string>? bound = null)
    {
        var kept = new List<string>();
        if (pinned is not null)
        {
            kept.Add(pinned);
        }

        foreach (var folder in bound ?? [])
        {
            if (!kept.Any(one => RealClaude.SameFolder(one, folder)))
            {
                kept.Add(folder);
            }
        }

        string GroupOf(string folder) => kept.FirstOrDefault(one => RealClaude.SameFolder(folder, one)) ?? folder;

        var folders = new List<string>();
        foreach (var folder in kept.Take(pinned is null ? 0 : 1)
            .Concat(Sessions.Where(session => session.Environment == environment).Select(session => GroupOf(session.Folder)))
            .Concat(kept))
        {
            if (!folders.Contains(folder))
            {
                folders.Add(folder);
            }
        }

        var open = Open(environment);
        var groups = folders
            .Select(folder => new SessionGroup(
                folder,
                SessionName.FolderName(folder),
                [.. open.Where(session => GroupOf(session.Folder) == folder).OrderBy(PlaceOf)]))
            .ToList();
        return [.. groups.Where(group => group.Sessions.Count > 0
            || group.Folder == pinned
            || kept.Contains(group.Folder) && !groups.Any(inner => inner.Sessions.Count > 0 && FolderPaths.Below(group.Folder, inner.Folder)))];
    }

    /// Where the sessions of an agent stand in a group: a stable sort keeps their own order.
    private static int PlaceOf(TerminalSession session)
    {
        if (session.Kind == SessionKind.Shell)
        {
            return int.MaxValue;
        }

        var at = AgentCatalog.All.ToList().FindIndex(agent => agent.Id == session.Agent);
        return at < 0 ? AgentCatalog.All.Count : at;
    }

    /// The sessions of an environment as the person sees them, from the top row down.
    private List<TerminalSession> Listed(string environment) =>
        [.. Groups(environment).SelectMany(group => group.Sessions)];

    /// The session the window opens on in an environment: the one open there last, or the top row.
    public TerminalSession? ToOpen(string environment) =>
        Listed(environment) is var listed && listed.Find(session => session.Id == LastIn.GetValueOrDefault(environment)) is { } last ? last : listed.FirstOrDefault();

    // ---- changing the list ----

    /// A new session at the end of the list. An empty name becomes the folder with a number. An
    /// id that is already taken, or one without an environment or a folder, changes nothing.
    public TerminalSessions Add(string id, string environment, string folder, string name, long now, SessionKind kind = SessionKind.Agent, string agent = AgentCatalog.ClaudeId)
    {
        var place = SessionName.FolderPath(folder);
        if (id.Length == 0 || environment.Length == 0 || place.Length == 0 || Find(id) is not null)
        {
            return this;
        }

        var given = SessionName.Clean(name);
        var session = new TerminalSession(
            id,
            environment,
            place,
            given.Length > 0 ? given : SessionName.Default(place, NamesIn(environment, place)))
        {
            Kind = kind,
            Agent = agent,
            LastUsed = now,
        };

        return (this with { Sessions = [.. Sessions, session] }).WithLast(id);
    }

    /// The names the open sessions of a folder already have.
    public IReadOnlyList<string> NamesIn(string environment, string folder) =>
        [.. Open(environment).Where(session => session.Folder == SessionName.FolderPath(folder)).Select(session => session.Name)];

    /// An empty name changes nothing: a session is never left without one.
    public TerminalSessions Rename(string id, string name) =>
        SessionName.Clean(name) is { Length: > 0 } clean ? With(id, session => session with { Name = clean, Named = true }) : this;

    /// The agent named the conversation in its title (D-352). A name the person gave stays, and
    /// a shell keeps its own.
    public TerminalSessions Titled(string id, string name) =>
        SessionName.Clean(name) is { Length: > 0 } clean && Find(id) is { Named: false, Kind: SessionKind.Agent } session && session.Name != clean
            ? With(id, one => one with { Name = clean })
            : this;

    /// Claude Code has the conversation now.
    public TerminalSessions MarkStarted(string id) => With(id, session => session with { Started = true });

    /// The session goes on in this conversation. An empty id or the one it has changes nothing.
    public TerminalSessions MoveToConversation(string id, string conversation) =>
        conversation.Length == 0 || Find(id) is not { } session || session.ResumeId == conversation
            ? this
            : With(id, found => found with { Conversation = conversation == id ? "" : conversation });

    /// The session that went on in this conversation after /clear.
    public TerminalSession? OwnerOfConversation(string conversation) =>
        Sessions.FirstOrDefault(session => session.Conversation == conversation);

    public TerminalSessions Used(string id, long now) => With(id, session => session with { LastUsed = now });

    /// A renamed environment takes its sessions with it: they are known by its name.
    public TerminalSessions RenameEnvironment(string from, string to) =>
        from == to ? this : this with
        {
            Sessions = [.. Sessions.Select(session => session.Environment == from ? session with { Environment = to } : session)],
            LastIn = LastIn.ToDictionary(pair => pair.Key == from ? to : pair.Key, pair => pair.Value),
            Shown = Shown == from ? to : Shown,
        };

    /// The sessions after the settings changed under an open window. An environment keeps its
    /// folder of Claude Code when it is renamed, so the folder tells which old name is which new one.
    public TerminalSessions Follow(EnvironmentSettings before, EnvironmentSettings after)
    {
        var next = this;
        foreach (var old in before.Environments)
        {
            var renamed = after.Environments.FirstOrDefault(environment =>
                environment.Name != old.Name
                && environment.ConfigDirectories.SequenceEqual(old.ConfigDirectories, StringComparer.OrdinalIgnoreCase));
            if (renamed is not null && after.Environments.All(environment => environment.Name != old.Name))
            {
                next = next.RenameEnvironment(old.Name, renamed.Name);
            }
        }

        return next;
    }

    /// A closed session the palette found comes back to the list at its old place, and the window
    /// goes into it (D-346). A session in the list is only opened.
    public TerminalSessions Reopen(string id, long now) => Find(id) switch
    {
        null => this,
        { Closed: false } => Opened(id),
        _ => With(id, session => session with { Closed = false, LastUsed = now }).WithLast(id),
    };

    /// A conversation started outside Aiko joins the list as a session that Claude Code already
    /// has, so it starts with --resume (D-353). One that is already a session is reopened.
    public TerminalSessions Found(Conversation conversation, long now)
    {
        if (Find(conversation.Id) is not null)
        {
            return Reopen(conversation.Id, now);
        }

        var added = Add(conversation.Id, conversation.Environment, conversation.Folder, conversation.Name, now);
        return added.Find(conversation.Id) is null ? this : added.MarkStarted(conversation.Id);
    }

    /// The window shows this environment and in it this session, or none, as an environment without
    /// sessions. Nothing changes when it showed them already, so a redraw writes no file.
    public TerminalSessions Showing(string environment, string? id)
    {
        if (id is not null && Find(id) is { Closed: false } session && session.Environment == environment)
        {
            return LastId == id && Shown == environment ? this : WithLast(id);
        }

        return LastId is null && Shown == environment ? this : this with { LastId = null, Shown = environment };
    }

    /// The person went into this session.
    public TerminalSessions Opened(string id) => WithLast(id);

    /// The session is the one open last, in the window and in its environment.
    private TerminalSessions WithLast(string id) =>
        Find(id) is { Closed: false } session
            ? this with { LastId = id, Shown = session.Environment, LastIn = new Dictionary<string, string>(LastIn) { [session.Environment] = id } }
            : this;

    /// Takes the session out of the list. If it was the one the window was on, the window goes to
    /// its neighbour in the same environment: the row under it, or the one above.
    public TerminalSessions Close(string id)
    {
        if (Find(id) is not { Closed: false } closing)
        {
            return this;
        }

        var around = Listed(closing.Environment);
        var at = around.FindIndex(session => session.Id == id);
        var neighbour = at + 1 < around.Count ? around[at + 1] : at > 0 ? around[at - 1] : null;

        var next = With(id, session => session with { Closed = true });
        var lastIn = new Dictionary<string, string>(LastIn);
        if (lastIn.GetValueOrDefault(closing.Environment) == id)
        {
            lastIn.Remove(closing.Environment);
            if (neighbour is not null)
            {
                lastIn[closing.Environment] = neighbour.Id;
            }
        }

        return next with { LastId = LastId == id ? neighbour?.Id : LastId, LastIn = lastIn };
    }

    /// The window was closed at this place. It is kept in whole units; a place that is not a
    /// place at all changes nothing.
    public TerminalSessions Placed(WindowPlace place) =>
        Whole(place) is { } whole ? this with { Window = whole } : this;

    /// The width the person gave a side panel, or null when it keeps its default.
    public double? PaneWidth(Pane pane) => Panes.TryGetValue(PaneWidths.Key(pane), out var width) ? width : null;

    /// A side panel was dragged to this width. It is kept in whole units; a width that is not a
    /// width at all changes nothing.
    public TerminalSessions WithPane(Pane pane, double width)
    {
        if (!double.IsFinite(width) || width <= 0)
        {
            return this;
        }

        var panes = new Dictionary<string, double>(Panes) { [PaneWidths.Key(pane)] = Round(width) };
        return this with { Panes = panes };
    }

    /// The person dragged a session to another place in its folder: it now stands just before the
    /// session "before", or last when "before" is null (D-400). It moves among the sessions of its
    /// own agent, or among the command lines (D-661). Only they trade places, in the places they had
    /// in the list, so the order of the folders and of everything else stays. A session of another
    /// folder, environment or agent changes nothing.
    public TerminalSessions Moved(string id, string? before)
    {
        if (Find(id) is not { } moving || before == id)
        {
            return this;
        }

        bool Together(TerminalSession session) => session.Environment == moving.Environment && session.Folder == moving.Folder && PlaceOf(session) == PlaceOf(moving);
        if (before is not null && (Find(before) is not { } anchor || !Together(anchor)))
        {
            return this;
        }

        var places = Sessions.Select((session, at) => (session, at)).Where(pair => Together(pair.session)).Select(pair => pair.at).ToList();
        var order = places.Select(at => Sessions[at]).Where(session => session.Id != id).ToList();
        order.Insert(before is null ? order.Count : order.FindIndex(session => session.Id == before), moving);

        var next = Sessions.ToList();
        for (var at = 0; at < places.Count; at++)
        {
            next[places[at]] = order[at];
        }

        return this with { Sessions = next };
    }

    private TerminalSessions With(string id, Func<TerminalSession, TerminalSession> change) =>
        this with { Sessions = [.. Sessions.Select(session => session.Id == id ? change(session) : session)] };

    // ---- the file ----

    /// Never throws. A broken file is an empty list; a session without an id, an environment or
    /// a folder is left out, and so is a second session with an id that was already read.
    public static TerminalSessions FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Empty;
            }

            var sessions = new List<TerminalSession>();
            var kept = new List<string>();
            if (root.TryGetProperty("sessions", out var list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in list.EnumerateArray())
                {
                    if (!KnownKind(item))
                    {
                        kept.Add(item.GetRawText());
                    }
                    else if (SessionIn(item) is { } session && sessions.All(read => read.Id != session.Id))
                    {
                        sessions.Add(session);
                    }
                }
            }

            // What is remembered of an environment is a session that is open in it; anything else is forgotten.
            bool OpenIn(string environment, string? id) => sessions.Any(session => session.Id == id && !session.Closed && session.Environment == environment);
            var last = sessions.FirstOrDefault(session => session.Id == Word(root, "last") && !session.Closed);
            var lastIn = new Dictionary<string, string>();
            if (root.TryGetProperty("lastIn", out var remembered) && remembered.ValueKind == JsonValueKind.Object)
            {
                foreach (var pair in remembered.EnumerateObject().Where(pair => pair.Value.ValueKind == JsonValueKind.String && OpenIn(pair.Name, pair.Value.GetString())))
                {
                    lastIn[pair.Name] = pair.Value.GetString()!;
                }
            }

            if (last is not null)
            {
                lastIn[last.Environment] = last.Id;
            }

            return new TerminalSessions(sessions, last?.Id)
            {
                LastIn = lastIn,
                Shown = last?.Environment ?? (Word(root, "shown") is { Length: > 0 } shown ? shown : null),
                Window = root.TryGetProperty("window", out var window) ? PlaceIn(window) : null,
                Panes = root.TryGetProperty("panes", out var panes) ? PanesIn(panes) : new Dictionary<string, double>(),
                Reviewed = root.TryGetProperty("hooks", out var hooks) ? WordsIn(hooks) : new Dictionary<string, string>(),
                Kept = kept,
            };
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", SchemaVersion);
            writer.WriteStartArray("sessions");
            foreach (var session in Sessions)
            {
                writer.WriteStartObject();
                writer.WriteString("id", session.Id);
                writer.WriteString("environment", session.Environment);
                writer.WriteString("folder", session.Folder);
                writer.WriteString("name", session.Name);
                // A session of Claude Code is the old shape of the file: a shell and other agents are named.
                if (session.Kind == SessionKind.Shell || session.Agent != AgentCatalog.ClaudeId)
                {
                    writer.WriteString("kind", session.Kind == SessionKind.Shell ? ShellWord : session.Agent);
                }
                writer.WriteBoolean("started", session.Started);
                writer.WriteBoolean("closed", session.Closed);
                // Only a name the person gave is marked, so older files keep their shape.
                if (session.Named)
                {
                    writer.WriteBoolean("named", true);
                }
                writer.WriteNumber("lastUsed", session.LastUsed);
                if (session.Conversation.Length > 0)
                {
                    writer.WriteString("conversation", session.Conversation);
                }

                writer.WriteEndObject();
            }
            foreach (var raw in Kept)
            {
                writer.WriteRawValue(raw);
            }
            writer.WriteEndArray();
            var lastEnvironment = LastId is { } last ? Find(last)?.Environment : null;
            if (LastId is { } lastId)
            {
                writer.WriteString("last", lastId);
            }

            // The last session of the environment of "last" is "last" itself.
            if (LastIn.Where(pair => pair.Key != lastEnvironment).ToList() is { Count: > 0 } others)
            {
                writer.WriteStartObject("lastIn");
                foreach (var (environment, id) in others)
                {
                    writer.WriteString(environment, id);
                }

                writer.WriteEndObject();
            }

            if (Shown is { } shown && shown != lastEnvironment)
            {
                writer.WriteString("shown", shown);
            }
            if (Window is { } window)
            {
                writer.WriteStartObject("window");
                writer.WriteNumber("left", (long)window.Left);
                writer.WriteNumber("top", (long)window.Top);
                writer.WriteNumber("width", (long)window.Width);
                writer.WriteNumber("height", (long)window.Height);
                writer.WriteBoolean("maximized", window.Maximized);
                writer.WriteEndObject();
            }
            if (Panes.Count > 0)
            {
                writer.WriteStartObject("panes");
                foreach (var (key, width) in Panes.OrderBy(pane => pane.Key, StringComparer.Ordinal))
                {
                    writer.WriteNumber(key, (long)width);
                }

                writer.WriteEndObject();
            }
            if (Reviewed.Count > 0)
            {
                writer.WriteStartObject("hooks");
                foreach (var (folder, hash) in Reviewed.OrderBy(one => one.Key, StringComparer.Ordinal))
                {
                    writer.WriteString(folder, hash);
                }

                writer.WriteEndObject();
            }
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length) + "\n";
    }

    private static Dictionary<string, string> WordsIn(JsonElement item) =>
        item.ValueKind != JsonValueKind.Object ? []
            : item.EnumerateObject().Where(one => one.Value.ValueKind == JsonValueKind.String).ToDictionary(one => one.Name, one => one.Value.GetString()!);

    private const string ShellWord = "shell";

    /// No kind is Claude Code, the old shape of the file; a shell and the agents of the catalog are
    /// what this version runs.
    private static bool KnownKind(JsonElement item) =>
        item.ValueKind != JsonValueKind.Object
        || !item.TryGetProperty("kind", out var kind)
        || kind.ValueKind != JsonValueKind.String
        || kind.GetString() is "" or ShellWord
        || AgentCatalog.Find(kind.GetString()) is not null;

    private static TerminalSession? SessionIn(JsonElement item)
    {
        var id = Word(item, "id");
        var environment = Word(item, "environment");
        var folder = SessionName.FolderPath(Word(item, "folder"));
        if (id.Length == 0 || environment.Length == 0 || folder.Length == 0)
        {
            return null;
        }

        var name = SessionName.Clean(Word(item, "name"));
        return new TerminalSession(id, environment, folder, name.Length > 0 ? name : SessionName.FolderName(folder))
        {
            Kind = Word(item, "kind") == ShellWord ? SessionKind.Shell : SessionKind.Agent,
            Agent = AgentCatalog.Find(Word(item, "kind"))?.Id ?? AgentCatalog.ClaudeId,
            Started = Flag(item, "started"),
            Closed = Flag(item, "closed"),
            Named = Flag(item, "named"),
            // It becomes an argument of the agent, so only a real id is taken.
            Conversation = Guid.TryParseExact(Word(item, "conversation"), "D", out _) ? Word(item, "conversation") : "",
            LastUsed = item.TryGetProperty("lastUsed", out var used) && used.ValueKind == JsonValueKind.Number && used.TryGetInt64(out var seconds)
                ? seconds
                : 0,
        };
    }

    /// A place in the file needs all four numbers; a width or a height of zero or less is no place.
    private static WindowPlace? PlaceIn(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        double? Number(string key) =>
            node.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)
                ? number
                : null;

        return Number("left") is { } left && Number("top") is { } top && Number("width") is { } width && Number("height") is { } height
            ? Whole(new WindowPlace(left, top, width, height, Flag(node, "maximized")))
            : null;
    }

    /// Only the panels this version knows, each with a width above zero; the rest is dropped.
    private static Dictionary<string, double> PanesIn(JsonElement node)
    {
        var panes = new Dictionary<string, double>();
        if (node.ValueKind != JsonValueKind.Object)
        {
            return panes;
        }

        foreach (var pane in Enum.GetValues<Pane>())
        {
            var key = PaneWidths.Key(pane);
            if (node.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var width) && double.IsFinite(width) && width > 0)
            {
                panes[key] = Round(width);
            }
        }

        return panes;
    }

    private static WindowPlace? Whole(WindowPlace place)
    {
        double[] numbers = [place.Left, place.Top, place.Width, place.Height];
        if (!numbers.All(double.IsFinite) || place.Width <= 0 || place.Height <= 0)
        {
            return null;
        }

        return new WindowPlace(Round(place.Left), Round(place.Top), Round(place.Width), Round(place.Height), place.Maximized);
    }

    /// Half goes away from zero, as in Swift.
    private static double Round(double number) => Math.Round(number, MidpointRounding.AwayFromZero);

    private static string Word(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static bool Flag(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.True;
}
