using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// One environment as its chip at the bottom of the column shows it (D-595): its limit is the one
/// closer to its end (D-355), of the agent closer to its end, null when nothing is known yet, and the
/// counts are its agents that want attention.
sealed record TabView(string Name, bool Selected, Aiko.Core.Terminal.SessionCounts Sessions, Aiko.Core.Terminal.LimitBadge? Limit)
{
    /// The limit the window speaks for (LimitBadge.Open): of the agent of the open talk, of Claude with
    /// no talk open. The frame, the names of the folders and their glitches follow it.
    public LimitBadge? Open { get; init; } = Limit;

    /// How full the freest agent of the environment is (LimitBadge.Room), for the face.
    public int? Room { get; init; } = Limit?.Percent;

    public LimitTone Tone => Open?.Tone ?? LimitTone.Unknown;
}

/// A question in place of the terminal: stop something that still runs? Stop and Keep are the words
/// of its two buttons.
sealed record AskView(string Title, string Body, string Stop, string Keep);

/// Everything the window of the terminal draws at one moment. The panel only draws it; what is
/// in it is decided by the core and put together by the host. Terminal is the real terminal of
/// the chosen session (D-349), started when the session was first opened. Office is the screen of
/// the Office that is open, null while the agents are shown (D-595).
sealed record TerminalView(
    IReadOnlyList<TabView> Tabs,
    OfficePage? Office,
    IReadOnlyList<RowGroup> Groups,
    string Environment,
    string? SessionId,
    string? SessionName,
    MainView Main,
    AskView? Ask,
    TerminalSurface? Terminal,
    DateTimeOffset Now)
{
    /// The environment shown is near the end of its limit: its texts take the colour of the limit (D-537, D-613).
    public LimitStep LimitStep => WindowSignals.Step(Tabs.FirstOrDefault(tab => tab.Selected)?.Tone ?? LimitTone.Unknown, Tabs.FirstOrDefault(tab => tab.Selected)?.Open?.Percent, Office is not null);

    /// Claude Code of the chosen session ended by itself: Enter starts it again (D-351).
    public bool Stopped { get; init; }

    /// Why the chosen session has no terminal, null when it has one or has not been tried (D-421).
    public StartProblem? Problem { get; init; }

    /// The error Windows gave for StartProblem.Failed.
    public int ProblemCode { get; init; }

    /// The chosen session is a command line, not Claude Code.
    public bool Shell { get; init; }

    /// A program of the command line has the whole screen, such as vim or less: it reads the keys itself.
    public bool FullScreen { get; init; }

    /// The program of the chosen session in a sentence: «Claude Code», «Codex».
    public string Program { get; init; } = AgentCatalog.Claude.Program;

    /// The program of the chosen session takes the key of a new name itself: an agent that needs it
    /// (AgentDescription.OwnKeys) or a program with the whole screen.
    public bool ProgramRenames { get; init; }

    /// The agents of the environment for the plus of a folder: its own first (D-648).
    public IReadOnlyList<AgentDescription> Agents { get; init; } = [AgentCatalog.Claude];

    /// Ctrl+B folded the left column away for this window (D-558, D-595).
    public bool ListFolded { get; init; }

    /// Some environment has the persona on: the Agents chip shows the chibi, else square-terminal (D-199).
    public bool Persona { get; init; }

    /// The lens of the Office whose chip is lit at the bottom of the column: the Plan or the
    /// dashboard, and the one a release was opened whole through; null on a deck and the search.
    public OfficePage? OfficeLens { get; init; }

    /// The release or the card the chosen session works on, for the right of the terminal's top
    /// line (D-497, D-498); null when the session is not linked.
    public OfficeLineView? OfficeLine { get; init; }
}

/// The release or lone card of a session with the deck it belongs to, for its icon and colour.
sealed record OfficeLineView(Aiko.Core.Office.SessionLine Line, Aiko.Core.Office.OfficeDeck? Deck);
