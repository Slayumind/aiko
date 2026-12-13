namespace Aiko.Core.Office;

/// The history of the links of sessions (D-611). Every write of an Office goes through Follow, so a
/// link that is made, changed or taken away by the window or by an agent leaves its span; the
/// spend of an answer then finds the release of its own time (Of).
public static class SessionHistory
{
    /// Spans closed longer ago than this go: the spend journal reads no further back.
    public static readonly TimeSpan Kept = TimeSpan.FromDays(120);

    /// The history after a change from before to after, at now.
    public static OfficeData Follow(OfficeData before, OfficeData after, DateTimeOffset now)
    {
        var history = (after.SessionHistory ?? before.SessionHistory ?? []).ToList();
        var closed = new HashSet<string>(StringComparer.Ordinal);
        for (var at = 0; at < history.Count; at++)
        {
            var span = history[at];
            if (span.To is null && !after.Sessions.Any(link => Same(span, link)))
            {
                history[at] = span with { To = now };
                closed.Add(span.Session);
            }
        }

        foreach (var link in after.Sessions)
        {
            if (!history.Any(span => span.To is null && Same(span, link)))
            {
                // A link that moved on to another release or card starts now; a new link, or one
                // made before the history was kept, starts when it was made.
                history.Add(new SessionSpan
                {
                    Session = link.Session,
                    Deck = link.Deck,
                    Release = link.Release,
                    Card = link.Card,
                    From = closed.Contains(link.Session) ? now : link.Since,
                });
            }
        }

        history.RemoveAll(span => span.To is { } to && now - to > Kept);
        return after with { SessionHistory = history.Count == 0 ? null : history };
    }

    /// The span of the session at the moment, or null.
    public static SessionSpan? Of(OfficeData office, string session, DateTimeOffset at) =>
        office.SessionHistory?
            .Where(span => span.Session == session && span.From <= at && (span.To is not { } to || at < to))
            .OrderByDescending(span => span.From)
            .FirstOrDefault();

    private static bool Same(SessionSpan span, SessionLink link) =>
        span.Session == link.Session && span.Deck == link.Deck && span.Release == link.Release && span.Card == link.Card;
}
