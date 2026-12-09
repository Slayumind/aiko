using System.Globalization;
using System.Text;

namespace Aiko.Core.Office;

/// The plain English the Office tools answer with. The model reads it, so each line is short and
/// a refusal says why and what to do next.
public static class OfficeWords
{
    /// The words of the row (D-588), the same for the agent as for the window.
    public static string When(Horizon when) => when switch
    {
        Horizon.Today => "Today",
        Horizon.Tomorrow => "Tomorrow",
        Horizon.Week => "This week",
        Horizon.Later => "Later",
        _ => "Done",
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

    /// One short line: reference, title, when, release, and a mark for blockers.
    public static string CardLine(OfficeData office, OfficeCard card, string? session = null)
    {
        var line = new StringBuilder($"{OfficeRefs.Of(card)} · {card.Title} · {When(card.When)}");
        if (card.Release is { } number && office.FindRelease(number) is { } release)
        {
            line.Append(" · ").Append(Release(office, release));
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
        text.Line($"Deck: {card.Deck ?? "inbox"} · type: {Type(card.Type)} · when: {When(card.When)}");
        if (card.Release is { } number && office.FindRelease(number) is { } release)
        {
            text.Line($"In {Release(office, release)}");
            if (card.Wave is { } id && release.Waves.FirstOrDefault(w => w.Id == id) is { } wave)
            {
                text.Line($"In wave {wave.Id} · {wave.Name} · {(wave.Live ? "live" : "in progress")}");
            }
        }

        if (card.Repeat != CardRepeat.None)
        {
            text.Line($"Repeats: {card.Repeat.ToString().ToLowerInvariant()}");
        }

        if (card.Changed is { } changed)
        {
            text.Line("Changed: " + changed);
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
            AppendChecklist(text, card);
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
            text.Line().Line("Blocks: " + BlockedRefs(office, card));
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
        AppendChecklist(text, card);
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
                text.Line($"  {criterion.Id}. {Series.StateSigns.InRow(Series.StateSigns.OfWork(criterion.Done, blocked: false))} {criterion.Text}");
                if (criterion.Now is { } now)
                {
                    text.Line("     now: " + now);
                }
            }
        }

        // The cards by waves (D-592): each wave with its id and state, then the cards without one.
        var groups = OfficeWaves.Groups(office, release.Number);
        if (release.Waves.Count == 0 && groups.Count > 0)
        {
            text.Line().Line("Cards:");
        }

        foreach (var (wave, cards) in groups)
        {
            if (release.Waves.Count > 0)
            {
                text.Line().Line(wave is null
                    ? "Without a wave:"
                    : $"Wave {wave.Id} · {wave.Name} · {(wave.LiveAt is { } live ? "live since " + live.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "in progress")}:");
            }

            if (cards.Count == 0)
            {
                text.Line("  (no cards)");
            }

            foreach (var card in cards.OrderBy(c => c.When).ThenBy(c => c.Order).ThenBy(c => c.Number))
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
            "Refused: only the owner decides this. Ask him. If he asked for exactly this change in so many words, call again with ownerAsked: true.",
        OfficeRefusal.OpenChecklist =>
            $"Refused: {what ?? "the card"} has {count} open checklist item{(count == 1 ? "" : "s")}. Tick each one or remove it with office_check, then mark the card done.",
        OfficeRefusal.OpenCriteria =>
            $"Refused: {what ?? "the release"} has {count} criteri{(count == 1 ? "on" : "a")} without a tick. It ships only with every criterion ticked.",
        OfficeRefusal.EmptyTitle => "Refused: the text is empty.",
        OfficeRefusal.OtherDeck => "Refused: the card is not in the release of this session.",
        OfficeRefusal.HeldCriterion =>
            $"Refused: {count} open blocker{(count == 1 ? " holds" : "s hold")} this criterion. Close the blocker first, or take it off the criterion with office_set_release.",
        OfficeRefusal.Shipped => "Refused: this release is shipped or this goal reached. It takes no changes.",
        OfficeRefusal.BlockLoop => "Refused: a blocker that blocks other cards keeps its type.",
        OfficeRefusal.Edge => "Refused: the card is at the end of the row, or done. Mark it done with office_move when: done, or move a done card back by its name.",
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
            : $"{OfficeRefs.Of(blocker)} blocks {BlockedRefs(office, blocker)} now.";

    /// The refs of the cards a blocker holds: «AIKO-12, #40» for a card that is gone.
    private static string BlockedRefs(OfficeData office, OfficeCard blocker) =>
        string.Join(", ", blocker.Blocks.Select(n => office.FindCard(n) is { } c ? OfficeRefs.Of(c) : "#" + n));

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

    /// The checklist as the agent reads it. Only open: the done items are left out.
    internal static void AppendChecklist(StringBuilder text, OfficeCard card, bool onlyOpen = false)
    {
        foreach (var item in Checklist.Items(card.Description).Where(i => !onlyOpen || !i.Done))
        {
            text.Line($"  {item.Index + 1}. {Series.StateSigns.InRow(Series.StateSigns.OfWork(item.Done, blocked: false))} {item.Text}");
        }
    }
}

/// Lines end with "\n" on every system. AppendLine would write "\r\n" on Windows, and the same
/// reply must read the same on the Mac.
internal static class OfficeLines
{
    public static StringBuilder Line(this StringBuilder text, string line = "") => text.Append(line).Append('\n');
}
