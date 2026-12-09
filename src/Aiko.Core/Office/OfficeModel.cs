using System.Text.Json.Serialization;

namespace Aiko.Core.Office;

/// When a card is done (D-575, D-588): one row from a promise to an intent, and done at its end.
/// Today is a promise (work goes), Tomorrow a forecast, Week an intent for the end of the week,
/// Later the queue of the deck, where the order is the priority.
[JsonConverter(typeof(JsonStringEnumConverter<Horizon>))]
public enum Horizon
{
    Today,
    Tomorrow,
    Week,
    Later,
    Done,
}

/// What kind of work a card is. A type is not a horizon: a blocker still stands in some column.
[JsonConverter(typeof(JsonStringEnumConverter<CardType>))]
public enum CardType
{
    Task,
    Debt,
    Idea,

    /// Something work waits for: a decision or a set of questions. It blocks other cards.
    Blocker,
}

/// A product has releases with versions; an area has goals and no versions (D-471).
[JsonConverter(typeof(JsonStringEnumConverter<DeckKind>))]
public enum DeckKind
{
    Product,
    Area,
}

/// How a duty comes back. There is no day of the week and no month on purpose (D-507).
[JsonConverter(typeof(JsonStringEnumConverter<CardRepeat>))]
public enum CardRepeat
{
    None,
    Daily,
    Weekly,
}

/// Who asks for a change. The agent may not change a release or delete anything without the
/// owner's word (D-469).
public enum OfficeActor
{
    Owner,
    Agent,

    /// The agent, and the owner asked for this change in so many words.
    AgentOnRequest,
}

/// One project. The code is the short name in card references: AIKO-571.
public sealed record OfficeDeck
{
    public required string Code { get; init; }

    public required string Name { get; init; }

    /// A key of the icon set (assets/icons/DECK-KEYS.txt).
    public string Icon { get; init; } = "modules";

    /// One of the deck colours (D-476).
    public string Color { get; init; } = "muted";

    public DeckKind Kind { get; init; } = DeckKind.Product;

    public string Description { get; init; } = "";

    /// Project folders where sessions of this deck run. The Office writes nothing into them (D-495).
    public IReadOnlyList<string> Folders { get; init; } = [];
}

public sealed record OfficeComment
{
    public required DateTimeOffset At { get; init; }

    /// "owner", "agent", or a name kept from the site.
    public string Author { get; init; } = "owner";

    public required string Body { get; init; }
}

public sealed record OfficeCard
{
    public required int Number { get; init; }

    /// The deck code. Null is the inbox: cards without a deck.
    public string? Deck { get; init; }

    public required string Title { get; init; }

    /// Markdown. Lines "- [ ]" and "- [x]" are the checklist.
    public string Description { get; init; } = "";

    public Horizon When { get; init; } = Horizon.Later;

    public CardType Type { get; init; } = CardType.Task;

    /// The number of a release or a goal, of this deck or of another one (D-564).
    public int? Release { get; init; }

    /// The id of the wave of its release this card goes to production with, or null for a card of
    /// the release without a wave (D-592).
    public int? Wave { get; init; }

    /// The id of the criterion of its release this card serves. A blocker holds that criterion: it
    /// takes no tick while the blocker is open; the other criteria do (D-564).
    public int? Criterion { get; init; }

    public CardRepeat Repeat { get; init; } = CardRepeat.None;

    /// When a repeating card comes back. Set when it is done or skipped.
    public DateOnly? RepeatsOn { get; init; }

    /// The place in its horizon, in the whole environment: smaller is higher. A deck shows its own
    /// cards in this order.
    public double Order { get; init; }

    /// The cards this blocker blocks.
    public IReadOnlyList<int> Blocks { get; init; } = [];

    public IReadOnlyList<OfficeComment> Comments { get; init; } = [];

    public required DateTimeOffset Created { get; init; }

    public DateTimeOffset? DoneAt { get; init; }

    /// What changed for the person when the card was done, in one line, written by whoever closed
    /// it (AIKO-626). Null while the card is open, and for a card done without one.
    public string? Changed { get; init; }

    /// Set only in the archive file.
    public DateTimeOffset? ArchivedAt { get; init; }

    /// An agent moved the card to Done and the judge checks it at the end of the agent's turn
    /// (D-603). Null when nobody waits for the judge.
    public JudgeRequest? Judging { get; init; }

    /// The last verdict of the judge on each item of the checklist, by the text of the item. Null
    /// before the first verdict.
    public IReadOnlyList<ItemVerdict>? Verdicts { get; init; }

    /// How many verdicts in a row did not accept every item. After three the judge lets the turn
    /// end and the card waits for the owner (D-603). Not written while it is 0.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int JudgeRounds { get; init; }

    [JsonIgnore]
    public bool Done => When == Horizon.Done;
}

/// A move to Done that waits for the judge (D-603): who asked (the id of the session in the terminal
/// of Aiko, or the folder of a session outside it), the line of what changed, and when.
public sealed record JudgeRequest
{
    public required string Who { get; init; }

    public string? Changed { get; init; }

    public required DateTimeOffset Asked { get; init; }
}

/// The judge on one item of a checklist: proven or not, and by what or why not, in one line.
public sealed record ItemVerdict
{
    public required string Item { get; init; }

    public bool Proven { get; init; }

    public string Why { get; init; } = "";
}

public sealed record ReleaseCriterion
{
    public required int Id { get; init; }

    public required string Text { get; init; }

    public bool Done { get; init; }

    /// What a person can do now that the criterion is ticked, in one line, written by whoever
    /// ticked it (D-553). Null while it is open, and for a tick without one.
    public string? Now { get; init; }
}

/// A part of a release that goes to production on its own (D-592): «Волна 3 из 6 на проде». It has
/// no criteria; the criteria stay with the release, and the checks of a rollout live in a card of
/// the wave.
public sealed record ReleaseWave
{
    /// Its id in the release, kept when waves are renamed or others go.
    public required int Id { get; init; }

    public required string Name { get; init; }

    /// When it went live; null while it is in progress.
    public DateTimeOffset? LiveAt { get; init; }

    [JsonIgnore]
    public bool Live => LiveAt is not null;
}

/// A release moved out of the month it was promised for (D-474).
public sealed record ReleaseMove
{
    /// "2026-10": the month it was promised for.
    public required string From { get; init; }

    /// The month it went to, or null for "later".
    public string? To { get; init; }

    public required DateOnly On { get; init; }
}

/// A release of a product or a goal of an area: the deck's kind tells which.
public sealed record OfficeRelease
{
    public required int Number { get; init; }

    public required string Deck { get; init; }

    public required string Name { get; init; }

    public string Goal { get; init; } = "";

    public IReadOnlyList<ReleaseCriterion> Criteria { get; init; } = [];

    /// The waves of the release in their order (D-592); a goal of an area has none.
    public IReadOnlyList<ReleaseWave> Waves { get; init; } = [];

    /// "2026-11" for this or next month, null for "later".
    public string? Month { get; init; }

    /// The place in its roadmap column: in "later" this is the priority.
    public int Order { get; init; }

    public IReadOnlyList<ReleaseMove> Moves { get; init; } = [];

    /// Shipped for a product, reached for an area.
    public DateTimeOffset? ShippedAt { get; init; }

    /// The versions and the review of a release come from the import of the site's Office: no
    /// screen sets them yet, and they are kept so an imported release loses nothing.
    public string? FromVersion { get; init; }

    public string? ToVersion { get; init; }

    public DateTimeOffset? ReviewedAt { get; init; }

    [JsonIgnore]
    public bool Shipped => ShippedAt is not null;
}

/// A session of the terminal that works on a release, a goal or one card without a release (D-497).
public sealed record SessionLink
{
    public required string Session { get; init; }

    public required string Deck { get; init; }

    public int? Release { get; init; }

    /// The card without a release, or the card the session works on now ("now in session …").
    public int? Card { get; init; }

    public required DateTimeOffset Since { get; init; }
}

/// The Office of one environment, as it lies in office.json.
public sealed record OfficeData
{
    /// 2: one horizon instead of a status and a focus (D-588). A file of schema 1 is turned into
    /// it on read (OfficeMigration).
    public const int CurrentSchema = 2;

    public const int DefaultDailyNorm = 5;

    public static readonly OfficeData Empty = new();

    public int Schema { get; init; } = CurrentSchema;

    /// The number the next card gets. Numbers are never used twice.
    public int NextCard { get; init; } = 1;

    public int NextRelease { get; init; } = 1;

    public IReadOnlyList<OfficeDeck> Decks { get; init; } = [];

    public IReadOnlyList<OfficeCard> Cards { get; init; } = [];

    public IReadOnlyList<OfficeRelease> Releases { get; init; } = [];

    /// The day focus is about. When the calendar moves past it, the day rolls over (OfficeDay).
    public DateOnly? Day { get; init; }

    /// How many cards a day holds in this environment (D-491).
    public int DailyNorm { get; init; } = DefaultDailyNorm;

    /// How many open cards of the week the last new week sent first into Later (D-588): the empty
    /// week of the Plan says so until the next new week. Not written while it is 0.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Carried { get; init; }

    public IReadOnlyList<SessionLink> Sessions { get; init; } = [];

    public OfficeDeck? FindDeck(string? code) =>
        code is null ? null : Decks.FirstOrDefault(d => d.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase));

    public OfficeCard? FindCard(int number) => Cards.FirstOrDefault(c => c.Number == number);

    public OfficeRelease? FindRelease(int number) => Releases.FirstOrDefault(r => r.Number == number);

    public int FirstFreeCard => Math.Max(NextCard, Cards.Select(c => c.Number).DefaultIfEmpty(0).Max() + 1);

    public int FirstFreeRelease => Math.Max(NextRelease, Releases.Select(r => r.Number).DefaultIfEmpty(0).Max() + 1);
}

/// The archive of one environment, a file of its own beside the Office (D-487).
public sealed record OfficeArchive
{
    public const int CurrentSchema = OfficeData.CurrentSchema;

    public static readonly OfficeArchive Empty = new();

    public int Schema { get; init; } = CurrentSchema;

    public IReadOnlyList<OfficeCard> Cards { get; init; } = [];
}
