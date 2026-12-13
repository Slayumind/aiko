using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

/// D-611: the history of the links of sessions follows every write of an Office.
public class SessionHistoryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    private static SessionLink Link(int? release, int? card = null, DateTimeOffset? since = null) =>
        new() { Session = "s1", Deck = "AIKO", Release = release, Card = card, Since = since ?? T0 };

    [Fact]
    public void A_link_that_was_there_before_the_history_starts_when_it_was_made()
    {
        var office = OfficeData.Empty with { Sessions = [Link(44, since: T0.AddHours(-3))] };
        var after = SessionHistory.Follow(office, office, T0);
        var span = Assert.Single(after.SessionHistory!);
        Assert.Equal(T0.AddHours(-3), span.From);
        Assert.Null(span.To);
    }

    [Fact]
    public void A_link_taken_away_closes_its_span_and_keeps_it()
    {
        var linked = SessionHistory.Follow(OfficeData.Empty, OfficeData.Empty with { Sessions = [Link(44)] }, T0);
        var unlinked = SessionHistory.Follow(linked, linked with { Sessions = [] }, T0.AddHours(2));
        var span = Assert.Single(unlinked.SessionHistory!);
        Assert.Equal(T0.AddHours(2), span.To);
        Assert.Equal(44, SessionHistory.Of(unlinked, "s1", T0.AddHours(1))?.Release);
        Assert.Null(SessionHistory.Of(unlinked, "s1", T0.AddHours(3)));
    }

    [Fact]
    public void A_link_that_moves_to_a_card_starts_a_new_span_now()
    {
        var linked = SessionHistory.Follow(OfficeData.Empty, OfficeData.Empty with { Sessions = [Link(44)] }, T0);
        var moved = SessionHistory.Follow(linked, linked with { Sessions = [Link(44, card: 600)] }, T0.AddHours(1));
        Assert.Equal(2, moved.SessionHistory!.Count);
        Assert.Equal(600, SessionHistory.Of(moved, "s1", T0.AddHours(2))?.Card);
        Assert.Null(SessionHistory.Of(moved, "s1", T0.AddMinutes(30))?.Card);
    }

    [Fact]
    public void A_write_without_a_change_of_links_changes_no_history()
    {
        var linked = SessionHistory.Follow(OfficeData.Empty, OfficeData.Empty with { Sessions = [Link(44)] }, T0);
        Assert.Equal(linked.SessionHistory, SessionHistory.Follow(linked, linked, T0.AddHours(5)).SessionHistory);
        Assert.Null(SessionHistory.Follow(OfficeData.Empty, OfficeData.Empty, T0).SessionHistory);
    }

    [Fact]
    public void Spans_closed_long_ago_go()
    {
        var linked = SessionHistory.Follow(OfficeData.Empty, OfficeData.Empty with { Sessions = [Link(44)] }, T0);
        var unlinked = SessionHistory.Follow(linked, linked with { Sessions = [] }, T0);
        Assert.Null(SessionHistory.Follow(unlinked, unlinked, T0 + SessionHistory.Kept + TimeSpan.FromDays(1)).SessionHistory);
    }
}
