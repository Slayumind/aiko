using System.Globalization;
using System.Text;

namespace Aiko.Core.Office;

/// What a linked session works on: a release with the card in work (null before the first one and
/// after it is done), or one card without a release (Release is null).
public sealed record WorkNow(OfficeRelease? Release, OfficeCard? Card);

/// The block "work now" of the start text (D-547): the release with its goal and open criteria, and
/// the card in work with its checklist and its last comment. It survives a compaction, so the agent
/// goes on without asking again. Ticked criteria are never shown.
public static class OfficeWorkNow
{
    /// The last comment is cut to this many characters, the cut mark included.
    public const int CommentMax = 1_500;

    /// How much of the card is left out to fit: first the last comment, then the closed items.
    private enum Trim
    {
        Whole,
        NoComment,
        OpenItemsOnly,
    }

    /// Null when the session is not linked, or what it was linked to is gone.
    public static WorkNow? Of(OfficeData office, string? session)
    {
        if (session is null || OfficeSessions.Of(office, session) is not { } link)
        {
            return null;
        }

        if (link.Release is { } number)
        {
            return office.FindRelease(number) is { } release
                ? new WorkNow(release, link.Card is { } card && office.FindCard(card) is { Status: not CardStatus.Done } open ? open : null)
                : null;
        }

        return link.Card is { } loose && office.FindCard(loose) is { } found ? new WorkNow(null, found) : null;
    }

    /// The block in at most room characters: whole, then without the last comment, then without
    /// the closed items. A block still too long is cut at the room, so the hook never goes over.
    public static string? Fit(OfficeData office, WorkNow work, int room)
    {
        var text = "";
        foreach (var trim in Enum.GetValues<Trim>())
        {
            text = Text(office, work, trim);
            if (text.Length <= room)
            {
                return text;
            }
        }

        return room > 1 ? Prefix(text, room - 1) + "…" : null;
    }

    public static string Cut(string body) => body.Length <= CommentMax ? body : Prefix(body, CommentMax - 1) + "…";

    /// The first units of a text, one fewer when the last would be the first half of an emoji:
    /// half a character cannot go into JSON.
    private static string Prefix(string text, int units) =>
        text[..(units > 0 && char.IsHighSurrogate(text[units - 1]) ? units - 1 : units)];

    private static string Text(OfficeData office, WorkNow work, Trim trim)
    {
        var text = new StringBuilder("Work now:\n");
        if (work.Release is { } release)
        {
            AppendRelease(text, office, release);
            if (work.Card is null)
            {
                text.Line("No card is in work yet.");
            }
        }

        if (work.Card is { } card)
        {
            text.Line(work.Release is null
                ? $"This session works on the card {OfficeRefs.Of(card)} · {card.Title}"
                : $"Card in work: {OfficeRefs.Of(card)} · {card.Title}");
            AppendCard(text, card, trim);
        }

        return text.ToString().TrimEnd('\n');
    }

    private static void AppendRelease(StringBuilder text, OfficeData office, OfficeRelease release)
    {
        text.Line($"This session works on {OfficeWords.Release(office, release)}");
        if (release.Goal.Length > 0)
        {
            text.Line("Goal: " + release.Goal);
        }

        if (release.Criteria.Count == 0)
        {
            return;
        }

        var open = release.Criteria.Where(c => !c.Done).ToList();
        text.Line(open.Count == 0 ? "Open criteria: none, every criterion is ticked." : "Open criteria:");
        foreach (var criterion in open)
        {
            text.Line($"  {criterion.Id}. {criterion.Text}");
        }
    }

    private static void AppendCard(StringBuilder text, OfficeCard card, Trim trim)
    {
        var items = Checklist.Items(card.Description);
        var onlyOpen = trim == Trim.OpenItemsOnly;
        if (items.Count > 0)
        {
            text.Line($"Checklist ({items.Count(i => i.Done)} of {items.Count} done{(onlyOpen ? ", the done items are left out" : "")}):");
            foreach (var item in items.Where(i => !onlyOpen || !i.Done))
            {
                text.Line($"  {item.Index + 1}. [{(item.Done ? "x" : " ")}] {item.Text}");
            }
        }

        if (card.Comments.Count > 0 && trim == Trim.Whole)
        {
            var last = card.Comments[^1];
            text.Line($"Last comment, {last.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} {last.Author}: {Cut(last.Body)}");
        }

        var leftOut = (trim != Trim.Whole && card.Comments.Count > 0) || (onlyOpen && items.Any(i => i.Done));
        if (leftOut)
        {
            text.Line($"office_show {OfficeRefs.Of(card)} gives the whole card.");
        }
    }
}
