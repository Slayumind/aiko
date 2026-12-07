using System.Globalization;
using System.Text;

namespace Aiko.Core.Office;

/// The plain English the Office tools answer with. The model reads it, so each line is short and
/// a refusal says why and what to do next.
public static class OfficeWords
{
    public static string Status(CardStatus status) => status switch
    {
        CardStatus.Backlog => "Backlog",
        CardStatus.Todo => "To do",
        _ => "Done",
    };

    public static string List(FocusList list) => list switch
    {
        FocusList.Today => "Today",
        FocusList.Tomorrow => "Tomorrow",
        _ => "Later this week",
    };

    public static string Column(RoadmapColumn column) => column switch
    {
        RoadmapColumn.ThisMonth => "This month",
        RoadmapColumn.NextMonth => "Next month",
        _ => "Later",
    };

    public static string Type(CardType type) => type.ToString().ToLowerInvariant();

    /// "release #3 Cards & Decks", or "goal #3 …" in an area.
    public static string Release(OfficeData office, OfficeRelease release) =>
        $"{(office.FindDeck(release.Deck)?.Kind == DeckKind.Area ? "goal" : "release")} #{release.Number} {release.Name}";

    /// One short line: reference, title, status, release, and marks for focus and blockers.
    public static string CardLine(OfficeData office, OfficeCard card, string? session = null)
    {
        var line = new StringBuilder($"{OfficeRefs.Of(card)} · {card.Title} · {Status(card.Status)}");
        if (card.Release is { } number && office.FindRelease(number) is { } release)
        {
            line.Append(" · ").Append(Release(office, release));
        }

        if (card.Focus is { } focus)
        {
            line.Append(" · ").Append(List(focus.List));
            if (focus.Must)
            {
                line.Append(" (must)");
            }
        }

        if (OfficeCards.BlockersOf(office, card.Number).Count > 0)
        {
            line.Append(" · blocked");
        }

        if (OfficeSessions.HolderOf(office, card.Number) is { } holder)
        {
            line.Append(holder.Session == session ? " · now in this session" : " · now in another session");
        }

        return line.ToString();
    }

    /// The whole card: what it is, where it stands, its text, its checklist with numbers, the
    /// blockers and the comments.
    public static string CardDetails(OfficeData office, OfficeCard card, string? session)
    {
        var text = new StringBuilder();
        text.Line($"{OfficeRefs.Of(card)} · {card.Title}");
        text.Line($"Deck: {card.Deck ?? "inbox"} · type: {Type(card.Type)} · status: {Status(card.Status)}");
        if (card.Release is { } number && office.FindRelease(number) is { } release)
        {
            text.Line($"In {Release(office, release)}");
        }

        if (card.Focus is { } focus)
        {
            text.Line($"Date: {List(focus.List)}{(focus.Must ? ", must (the owner's mark)" : "")}");
        }

        if (card.Repeat != CardRepeat.None)
        {
            text.Line($"Repeats: {card.Repeat.ToString().ToLowerInvariant()}");
        }

        if (OfficeSessions.HolderOf(office, card.Number) is { } holder)
        {
            text.Line(holder.Session == session
                ? "Now in this session."
                : $"Now in session {holder.Session}: another session works on it, do not take it.");
        }

        var prose = Checklist.Prose(card.Description);
        if (prose.Length > 0)
        {
            text.Line().Line(prose);
        }

        var items = Checklist.Items(card.Description);
        if (items.Count > 0)
        {
            text.Line().Line($"Checklist ({items.Count(i => i.Done)} of {items.Count} done):");
            AppendChecklist(text, items);
        }

        var blockers = OfficeCards.BlockersOf(office, card.Number);
        if (blockers.Count > 0)
        {
            text.Line().Line("Blocked by:");
            foreach (var blocker in blockers)
            {
                text.Line("  " + CardLine(office, blocker, session));
            }
        }

        if (card.Blocks.Count > 0)
        {
            text.Line().Line("Blocks: " + string.Join(", ", card.Blocks.Select(n => office.FindCard(n) is { } c ? OfficeRefs.Of(c) : "#" + n)));
        }

        if (card.Comments.Count > 0)
        {
            text.Line().Line("Comments:");
            foreach (var comment in card.Comments)
            {
                text.Line($"  {comment.At.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} {comment.Author}: {comment.Body.Replace("\n", "\n    ")}");
            }
        }

        return text.ToString().TrimEnd();
    }

    public static string ChecklistText(OfficeCard card)
    {
        var items = Checklist.Items(card.Description);
        if (items.Count == 0)
        {
            return $"{OfficeRefs.Of(card)} has no checklist.";
        }

        var text = new StringBuilder($"{OfficeRefs.Of(card)} checklist ({items.Count(i => i.Done)} of {items.Count} done):\n");
        AppendChecklist(text, items);
        return text.ToString().TrimEnd();
    }

    public static string ReleaseDetails(OfficeData office, OfficeRelease release, DateOnly today, string? session)
    {
        var (done, all) = OfficeReleases.Progress(office, release.Number);
        var text = new StringBuilder();
        text.Line($"{Release(office, release)} · deck {release.Deck}");
        text.Line(release.Shipped
            ? $"{(office.FindDeck(release.Deck)?.Kind == DeckKind.Area ? "Reached" : "Shipped")} {release.ShippedAt!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}."
            : $"Roadmap: {Column(OfficeReleases.ColumnOf(release, today))}{(release.Month is { } month ? $" ({month})" : "")}{(OfficeReleases.IsOverdue(release, today) ? ", overdue: the owner decides where it goes" : "")}.");
        text.Line($"Cards: {done} of {all} done.");
        if (release.Goal.Length > 0)
        {
            text.Line().Line("Goal: " + release.Goal);
        }

        if (release.Criteria.Count > 0)
        {
            text.Line().Line($"Criteria ({release.Criteria.Count(c => c.Done)} of {release.Criteria.Count} ticked):");
            foreach (var criterion in release.Criteria)
            {
                text.Line($"  {criterion.Id}. [{(criterion.Done ? "x" : " ")}] {criterion.Text}");
            }
        }

        var cards = office.Cards.Where(c => c.Release == release.Number)
            .OrderBy(c => c.Status == CardStatus.Done ? 1 : 0).ThenBy(c => c.Position).ToList();
        if (cards.Count > 0)
        {
            text.Line().Line("Cards:");
            foreach (var card in cards)
            {
                text.Line("  " + CardLine(office, card, session));
            }
        }

        return text.ToString().TrimEnd();
    }

    public static string Warning(OfficeTextWarning warning, int length = 0) => warning switch
    {
        OfficeTextWarning.LongTitle =>
            $"Note: the title has {length} characters. Keep it within {OfficeText.TitleMax}, so it fits one line of a list.",
        OfficeTextWarning.NoChecklist =>
            "Note: the card has no checklist. Add one line per result that can be checked with yes or no, unless the card is one small result.",
        OfficeTextWarning.LongDescription =>
            "Note: the description is longer than one or two sentences. Keep it short and move the details to the checklist or a comment.",
        OfficeTextWarning.CriteriaCount =>
            $"Note: the release has {length} criteria. Keep {OfficeText.CriteriaMin} to {OfficeText.CriteriaMax}: each one a result of the goal that can be checked with yes or no.",
        OfficeTextWarning.VagueCriterion =>
            "Note: a criterion uses a word that cannot be checked (works, better, fast, easy) and no number. Say what a person can do or see, or give a number and how it is measured.",
        OfficeTextWarning.CalendarCriterion =>
            "Note: a criterion waits for time to pass. A criterion is a check that can be done now.",
        _ => $"Note: the comment is long. Keep a few lines (up to {OfficeText.MaxCommentLines}): what changed and what is left.",
    };

    /// Why a change was refused and what to do instead.
    public static string Refusal(OfficeRefusal refusal, int count = 0, string? what = null) => refusal switch
    {
        OfficeRefusal.NotFound => $"Not found{(what is null ? "" : ": " + what)}. Check the reference with office_list or office_show.",
        OfficeRefusal.OwnerOnly =>
            "Refused: only the owner decides this (D-469). Ask him. If he asked for exactly this change in so many words, call again with ownerAsked: true.",
        OfficeRefusal.OpenChecklist =>
            $"Refused: {what ?? "the card"} has {count} open checklist item{(count == 1 ? "" : "s")}. Tick each one or remove it with office_check, then mark the card done (D-480).",
        OfficeRefusal.OpenCriteria =>
            $"Refused: {what ?? "the release"} has {count} criteri{(count == 1 ? "on" : "a")} without a tick. It ships only with every criterion ticked (D-515).",
        OfficeRefusal.EmptyTitle => "Refused: the text is empty.",
        OfficeRefusal.OtherDeck => "Refused: the card is not in the release of this session.",
        OfficeRefusal.HeldCriterion =>
            $"Refused: {count} open blocker{(count == 1 ? " holds" : "s hold")} this criterion. Close the blocker first, or take it off the criterion with office_set_release (D-564).",
        OfficeRefusal.Shipped => "Refused: this release is shipped or this goal reached. It takes no changes.",
        OfficeRefusal.BlockLoop => "Refused: a blocker that blocks other cards keeps its type.",
        OfficeRefusal.DoneCard => "Refused: a done card needs no date.",
        OfficeRefusal.TakenBySession => $"Refused: another session works on {what ?? "this card"} now. Take another card.",
        OfficeRefusal.BadCode => "Refused: a deck code is 2 to 6 Latin letters or digits, a letter first.",
        OfficeRefusal.CodeTaken => "Refused: this deck code is taken.",
        OfficeRefusal.Busy => "Aiko could not read or write the Office files just now. Nothing was changed. Try again.",
        _ => "Refused: the card does not repeat.",
    };

    /// "AIKO-5 blocks AIKO-6, AIKO-7 now.", or that it blocks nothing.
    public static string BlocksText(OfficeData office, OfficeCard blocker) =>
        blocker.Blocks.Count == 0
            ? $"{OfficeRefs.Of(blocker)} blocks no card now."
            : $"{OfficeRefs.Of(blocker)} blocks {string.Join(", ", blocker.Blocks.Select(n => office.FindCard(n) is { } c ? OfficeRefs.Of(c) : "#" + n))} now.";

    /// The answer to a block or an unblock. A block makes the card a blocker, and an unblock leaves
    /// it one, so the agent is told when the type changed and that it stays.
    public static string BlockChangeText(OfficeData office, OfficeCard before, OfficeCard after)
    {
        var text = BlocksText(office, after);
        if (before.Type != CardType.Blocker && after.Type == CardType.Blocker)
        {
            text = $"{OfficeRefs.Of(after)} was {WithArticle(Type(before.Type))} and is a blocker now. {text}";
        }
        else if (after.Type == CardType.Blocker && after.Blocks.Count == 0)
        {
            text += " It stays a blocker: office_edit changes its type.";
        }

        return text;
    }

    /// "a task", "an idea": the article a type word takes in English.
    private static string WithArticle(string word) => ("aeiou".Contains(word[0]) ? "an " : "a ") + word;

    /// A must card stays in Today until it is done: only the owner takes it out (D-484).
    public static string MustKept(string what) =>
        $"Refused: {what} has the owner's must mark. It stays in Today until it is done; only the owner takes it out, in the Aiko window (D-484).";

    private static void AppendChecklist(StringBuilder text, IReadOnlyList<ChecklistItem> items)
    {
        foreach (var item in items)
        {
            text.Line($"  {item.Index + 1}. [{(item.Done ? "x" : " ")}] {item.Text}");
        }
    }
}

/// Lines end with "\n" on every system. AppendLine would write "\r\n" on Windows, and the same
/// reply must read the same on the Mac.
internal static class OfficeLines
{
    public static StringBuilder Line(this StringBuilder text, string line = "") => text.Append(line).Append('\n');
}
