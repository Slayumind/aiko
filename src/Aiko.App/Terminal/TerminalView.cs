using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The tab of one environment in the title bar (D-535): its limit is the one closer to its end
/// (D-355), named only near the end (D-569), null when nothing is known yet, and the counts are its
/// sessions that want attention.
sealed record TabView(string Name, bool Selected, int Waiting, Aiko.Core.Terminal.LimitBadge? Limit, int Done = 0, int Stopped = 0)
{
    public LimitTone Tone => Limit?.Tone ?? LimitTone.Unknown;
}

/// A question in place of the terminal: stop something that still runs? Stop and Keep are the words
/// of its two buttons.
sealed record AskView(string Title, string Body, string Stop, string Keep);

/// Everything the window of the terminal draws at one moment. The panel only draws it; what is
/// in it is decided by the core and put together by the host. Terminal is the real terminal of
/// the chosen session (D-349), started when the session was first opened. Office is the section of
/// the Office that is open, null while the sessions are shown.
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
    /// The environment shown is near the end of its limit: its texts turn quiet violet (D-537).
    public bool NearLimit => WindowSignals.NearLimit(Tabs.FirstOrDefault(tab => tab.Selected)?.Tone ?? LimitTone.Unknown, Office is not null);

    /// Claude Code of the chosen session ended by itself: Enter starts it again (D-351).
    public bool Stopped { get; init; }

    /// Why the chosen session has no terminal, null when it has one or has not been tried (D-421).
    public StartProblem? Problem { get; init; }

    /// The error Windows gave for StartProblem.Failed.
    public int ProblemCode { get; init; }

    /// The chosen session is a command line, not Claude Code.
    public bool Shell { get; init; }

    /// Ctrl+B folded the list away for this window (D-558).
    public bool ListFolded { get; init; }

    /// The release or the card the chosen session works on, for the right of the terminal's top
    /// line (D-497, D-498); null when the session is not linked.
    public OfficeLineView? OfficeLine { get; init; }
}

/// The release or lone card of a session with the deck it belongs to, for its icon and colour.
sealed record OfficeLineView(Aiko.Core.Office.SessionLine Line, Aiko.Core.Office.OfficeDeck? Deck);
