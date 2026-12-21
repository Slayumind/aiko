namespace Aiko.Core.Terminal;

/// The colour of the one sign on the tray icon and the taskbar button (D-409, D-584): the most
/// important state among the sessions that wait for the person.
public enum BadgeKind
{
    None,

    /// Red: a session stopped by itself and was not opened yet. The most important.
    Stopped,

    /// Orange: an agent asks the person something.
    Waiting,

    /// Green: an agent ended its turn and is ready for more. The least important.
    Done,
}

/// The one sign on the tray icon and the taskbar button: one circle in the colour of the most
/// important state, with the number of all the sessions that wait for the person (D-584).
public sealed record SessionBadge(BadgeKind Kind, int Count)
{
    public static readonly SessionBadge None = new(BadgeKind.None, 0);

    /// The highest number with its own text: two digits do not fit a 16 px icon.
    public const int Most = 9;

    public string Text => Kind is BadgeKind.None ? "" : Count > Most ? $"{Most}+" : $"{Count}";

    /// While somebody waits, the number takes the whole tray icon in place of the rings (Keyline,
    /// release Cyberlution). Rows: spec/cases/notices, "tray".
    public bool FillsIcon => Kind != BadgeKind.None;
}

/// How many sessions wait, ended a turn, stopped and work (D-364, D-409), and the waiting session a
/// click on the mark of the island opens. A count stays until the person opens the session, like an
/// unread chat in a messenger. Rows: spec/cases/notices.
public sealed record SessionCounts(int Working, int Waiting, int Done, int Stopped, string? FirstWaiting)
{
    public static readonly SessionCounts None = new(0, 0, 0, 0, null);

    public bool IsEmpty => Working == 0 && Waiting == 0 && Done == 0 && Stopped == 0;

    /// Every sign with its number, the most important first (D-584, D-587): / stopped, ? asks you,
    /// ~ free, then * works. Tabs and the island draw them in this order and hide a zero.
    public IReadOnlyList<(Series.StateSign Sign, int Count)> Marks =>
        [.. new[]
        {
            (Series.StateSigns.OfSession(TerminalActivity.Waiting), Waiting),
            (Series.StateSigns.OfSession(TerminalActivity.Done), Done),
            (Series.StateSigns.OfSession(TerminalActivity.Exited), Stopped),
        }.OrderByDescending(mark => Series.StateSigns.Tone(mark.Item1))
            .Append((Series.StateSigns.OfSession(TerminalActivity.Working), Working))];

    /// One circle (D-584): its colour is the most important state, stopped, then asks, then ready
    /// for more; its number counts every session that waits for the person, of all three.
    public SessionBadge Badge =>
        Stopped > 0 ? new SessionBadge(BadgeKind.Stopped, Waiting + Stopped + Done)
        : Waiting > 0 ? new SessionBadge(BadgeKind.Waiting, Waiting + Done)
        : Done > 0 ? new SessionBadge(BadgeKind.Done, Done)
        : SessionBadge.None;

    /// The running terminals in the order of the list, with what each one does. A stopped
    /// session the person has seen since it stopped comes here as Idle (StoppedIsNews).
    public static SessionCounts Of(IEnumerable<(string Id, TerminalActivity Activity)> terminals)
    {
        var working = 0;
        var waiting = 0;
        var done = 0;
        var stopped = 0;
        string? first = null;
        foreach (var (id, activity) in terminals)
        {
            switch (activity)
            {
                case TerminalActivity.Working:
                    working++;
                    break;
                case TerminalActivity.Waiting:
                    waiting++;
                    first ??= id;
                    break;
                case TerminalActivity.Done:
                    done++;
                    break;
                case TerminalActivity.Exited:
                    stopped++;
                    break;
            }
        }

        return new SessionCounts(working, waiting, done, stopped, first);
    }

    /// A stop is news until the person sees the session after it. Both times in Unix milliseconds;
    /// a session seen in the same millisecond counts as seen.
    public static bool StoppedIsNews(long stoppedAt, long seenAt) => stoppedAt > seenAt;
}
