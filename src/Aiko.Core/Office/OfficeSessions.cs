namespace Aiko.Core.Office;

/// The line at the terminal of a linked session: a release with Done of All cards, or one card
/// without a release (Release is null, Card is its number).
public sealed record SessionLine(string Deck, int? Release, int? Card, string Name, int Done, int All);

/// Sessions of the terminal that work on a release, a goal, or one card without a release (D-497).
/// The card a session works on now is marked "now in session …", and a second session on the same
/// release does not take it (D-509).
public static class OfficeSessions
{
    /// Links the session to the release of this card, or to the card itself when it has no release.
    /// The card becomes the one the session works on now.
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

        return Put(office, new SessionLink { Session = session, Deck = deck, Release = card.Release, Card = number, Since = now });
    }

    public static OfficeResult LinkToRelease(OfficeData office, string session, int release, DateTimeOffset now) =>
        office.FindRelease(release) is not { } found
            ? OfficeResult.Refused(office, OfficeRefusal.NotFound)
            : Put(office, new SessionLink { Session = session, Deck = found.Deck, Release = release, Since = now });

    /// The session takes another card of its release to work on now.
    public static OfficeResult Take(OfficeData office, string session, int number)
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
            : Put(office, link with { Card = number });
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

    /// The next card of a release for the agent: first the ones in focus, then in the order of the
    /// columns, and never one another session works on (D-497). Skip leaves out one card: on "take
    /// another one" the agent does not get the card it works on now.
    public static OfficeCard? NextCard(OfficeData office, int release, string session, int? skip = null) =>
        office.Cards
            .Where(c => c.Release == release && c.Status != CardStatus.Done && c.Number != skip)
            .Where(c => HolderOf(office, c.Number) is not { } holder || holder.Session == session)
            .OrderBy(c => c.Focus is null ? 1 : 0)
            .ThenBy(c => c.Focus?.List ?? FocusList.Week)
            .ThenBy(c => c.Focus?.Order ?? 0)
            .ThenBy(c => c.Status == CardStatus.Todo ? 0 : 1)
            .ThenBy(c => c.Position)
            .FirstOrDefault();

    /// What the terminal of a session says on the right of its top line (D-497, D-498): the release
    /// or goal with how many of its cards are done, or the title of a card without a release. Null
    /// when the session is not linked, or what it was linked to is gone.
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

            var (done, all) = OfficeReleases.Progress(office, number);
            return new SessionLine(release.Deck, number, null, release.Name, done, all);
        }

        return link.Card is { } card && office.FindCard(card) is { } found
            ? new SessionLine(link.Deck, null, card, found.Title, 0, 0)
            : null;
    }

    private static OfficeResult Put(OfficeData office, SessionLink link) =>
        new(office with { Sessions = [.. office.Sessions.Where(s => s.Session != link.Session), link] }, Number: link.Card ?? link.Release);
}
