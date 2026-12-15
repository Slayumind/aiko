namespace Aiko.Core.Office;

/// The line at the terminal of a linked session: a release with Done of All cards, or one card
/// without a release (Release is null, Card is its number).
public sealed record SessionLine(string Deck, int? Release, int? Card, string Name, int Done, int All);

/// What a session can work on: a card, or a release or a goal.
public enum WorkKind
{
    Card,
    Release,
}

/// Sessions of the terminal that work on a release, a goal, or one card without a release (D-497).
/// The card a session works on now is marked "now in session …", and a second session on the same
/// release does not take it (D-509).
public static class OfficeSessions
{
    /// Links the session to the release of this card, or to the card itself when it has no release.
    /// The card becomes the one the session works on now, and work on it goes today: it comes last
    /// into Today (D-588). Over the daily norm the tool only warns (D-606).
    public static OfficeResult LinkToCard(OfficeData office, string session, int number, DateTimeOffset now)
    {
        if (office.FindCard(number) is not { Deck: { } deck } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (HolderOf(office, number) is { } holder && holder.Session != session)
        {
            return OfficeResult.Refused(office, OfficeRefusal.TakenBySession);
        }

        return Put(IntoToday(office, number, now), new SessionLink { Session = session, Deck = deck, Release = card.Release, Card = number, Since = now });
    }

    /// Whether linking this card would put one more card into Today: it is open and not there yet.
    public static bool ComesIntoToday(OfficeData office, int number) =>
        office.FindCard(number) is { Done: false, When: not Horizon.Today };

    private static OfficeData IntoToday(OfficeData office, int number, DateTimeOffset now) =>
        ComesIntoToday(office, number) ? OfficeCards.Move(office, number, Horizon.Today, now).Office : office;

    public static OfficeResult LinkToRelease(OfficeData office, string session, int release, DateTimeOffset now) =>
        office.FindRelease(release) is not { } found
            ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
            : Put(office, new SessionLink { Session = session, Deck = found.Deck, Release = release, Since = now });

    /// The session takes another card of its release to work on now; it comes into Today, as on a
    /// link (D-588).
    public static OfficeResult Take(OfficeData office, string session, int number, DateTimeOffset now)
    {
        if (Of(office, session) is not { } link || office.FindCard(number) is not { } card)
        {
            return OfficeResult.Refused(office, OfficeRefusal.NotFound);
        }

        if (HolderOf(office, number) is { } holder && holder.Session != session)
        {
            return OfficeResult.Refused(office, OfficeRefusal.TakenBySession);
        }

        return link.Release is { } release && card.Release != release
            ? OfficeResult.Refused(office, OfficeRefusal.OtherDeck)
            : Put(IntoToday(office, number, now), link with { Card = number });
    }

    /// The link follows the work (D-548): a change in the checklist of an open card of the session's
    /// release makes it the card of now, so the start text after a compaction names the right card.
    /// A done card, a card of another release, a card another session holds and a link to one card
    /// without a release leave the links as they are. A comment does not move the link: the agent
    /// writes one on the card it leaves.
    public static OfficeData Follow(OfficeData office, string session, int number)
    {
        if (Of(office, session) is not { Release: { } release } link
            || office.FindCard(number) is not { Done: false } card
            || card.Release != release
            || HolderOf(office, number) is { } holder && holder.Session != session)
        {
            return office;
        }

        return office with { Sessions = office.Sessions.Select(s => s.Session == session ? link with { Card = number } : s).ToList() };
    }

    /// The cross at the terminal: the session goes on, the cards stay as they are.
    public static OfficeData Unlink(OfficeData office, string session) =>
        office with { Sessions = office.Sessions.Where(s => s.Session != session).ToList() };

    /// Links of sessions that are no longer open go away when the window counts its sessions.
    public static OfficeData KeepOnly(OfficeData office, IReadOnlySet<string> openSessions) =>
        office with { Sessions = office.Sessions.Where(s => openSessions.Contains(s.Session)).ToList() };

    public static SessionLink? Of(OfficeData office, string session) =>
        office.Sessions.FirstOrDefault(s => s.Session == session);

    /// The session that works on this card now, if any.
    public static SessionLink? HolderOf(OfficeData office, int number) =>
        office.Sessions.FirstOrDefault(s => s.Card == number);

    /// The open session that works on a card or a release, the one place that answers it for every
    /// screen: Ctrl+Enter goes to it in place of starting a second one, and its sign stands on the
    /// row. A card has the session that holds it now (D-509); a release has the first of its open
    /// sessions, also one linked to a card of it only, as the office_session_link tool links. isOpen
    /// leaves out the links of sessions that are no longer open. Cases: spec/cases/office-sessions,
    /// "holder".
    public static SessionLink? Holder(OfficeData office, WorkKind kind, int number, Func<string, bool> isOpen) => kind == WorkKind.Card
        ? office.Sessions.FirstOrDefault(s => s.Card == number && isOpen(s.Session))
        : office.Sessions.Where(s => OnRelease(office, s, number) && isOpen(s.Session)).OrderBy(s => s.Since).FirstOrDefault();

    /// Whether a link works on a release: named in the link, or through the card it holds.
    private static bool OnRelease(OfficeData office, SessionLink link, int release) =>
        link.Release == release || (link.Card is { } card && office.FindCard(card)?.Release == release);

    /// The next card of a release for the agent: in the order of the row, nearest first, and never
    /// one another session works on (D-497). Skip leaves out one card: on "take
    /// another one" the agent does not get the card it works on now.
    public static OfficeCard? NextCard(OfficeData office, int release, string session, int? skip = null) =>
        office.Cards
            .Where(c => c.Release == release && !c.Done && c.Number != skip)
            .Where(c => HolderOf(office, c.Number) is not { } holder || holder.Session == session)
            .InRow()
            .FirstOrDefault();

    /// What the terminal of a session says on the right of its top line (D-497, D-498, D-530): the
    /// release or goal with how many of its criteria are ticked, or the title of a card without a
    /// release. Null when the session is not linked, or what it was linked to is gone.
    public static SessionLine? Line(OfficeData office, string session)
    {
        if (Of(office, session) is not { } link)
        {
            return null;
        }

        if (link.Release is { } number)
        {
            if (office.FindRelease(number) is not { } release)
            {
                return null;
            }

            return new SessionLine(release.Deck, number, null, release.Name, release.Criteria.Count(c => c.Done), release.Criteria.Count);
        }

        return link.Card is { } card && office.FindCard(card) is { } found
            ? new SessionLine(link.Deck, null, card, found.Title, 0, 0)
            : null;
    }

    /// Whether the panel at the terminal keeps the page it opened for a session. The page belongs to the
    /// link: the name on the frame opens and closes the panel, and it goes with the link, whoever
    /// took the link away (D-590).
    public static bool PanelStays(OfficeData office, string? worked, string? open) =>
        worked is not null && worked == open && Line(office, worked) is not null;

    /// The sign of the open session that works on a card or a release, or null without one. signs
    /// gives the sign of a session by its id, null for one that is not open.
    public static Series.StateSign? SignOf(OfficeData office, WorkKind kind, int number, Func<string, Series.StateSign?>? signs) =>
        signs is not null && Holder(office, kind, number, id => signs(id) is not null) is { } link ? signs(link.Session) : null;

    private static OfficeResult Put(OfficeData office, SessionLink link) =>
        new(office with { Sessions = [.. office.Sessions.Where(s => s.Session != link.Session), link] }, Number: link.Card ?? link.Release);
}
