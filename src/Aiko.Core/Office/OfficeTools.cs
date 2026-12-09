using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Aiko.Core.Office;

/// What one tool call gave: the text for the model, whether it is a refusal or an error, and the
/// Office after it. A call that changed nothing gives back the same book it got.
public sealed record OfficeToolOutcome(string Text, bool IsError, OfficeBook Book);

/// The arguments of a tool call. Numbers may come as numbers or as text ("3", "#3"), and a list
/// may come as one string: the model is not always exact, and a refusal for the form helps nobody.
public sealed record OfficeArgs(JsonElement Element)
{
    public string? Text(string name) =>
        McpWire.Text(Element, name) is { } text && text.Trim().Length > 0 ? text : null;

    public bool Flag(string name) => McpWire.Flag(Element, name) == true;

    public bool? MaybeFlag(string name) => McpWire.Flag(Element, name);

    public int? Number(string name)
    {
        if (Element.ValueKind != JsonValueKind.Object || !Element.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(value.GetString()!.Trim().TrimStart('#'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) => number,
            _ => null,
        };
    }

    public IReadOnlyList<string> List(string name)
    {
        if (Element.ValueKind != JsonValueKind.Object || !Element.TryGetProperty(name, out var value))
        {
            return [];
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()!],
            JsonValueKind.Array => value.EnumerateArray()
                .Select(item => item.ValueKind switch
                {
                    JsonValueKind.String => item.GetString(),
                    JsonValueKind.Number => item.GetRawText(),
                    _ => null,
                })
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item!)
                .ToList(),
            _ => [],
        };
    }

    /// The owner's word (D-469): the agent says the owner asked for this change in so many words.
    public OfficeActor Actor => Flag("ownerAsked") ? OfficeActor.AgentOnRequest : OfficeActor.Agent;
}

/// The Office tools. Each reads its arguments, calls the Office core and says the result in plain
/// words. No rule is decided here: a refusal always comes from the core (D-469).
public static class OfficeTools
{
    public const string Author = "agent";

    public const int DefaultLimit = 40;

    public static OfficeToolOutcome Call(string? tool, JsonElement arguments, OfficeServerInput input)
    {
        var args = new OfficeArgs(arguments);
        return tool switch
        {
            OfficeToolList.Decks => Decks(input),
            OfficeToolList.DeckAdd => DeckAdd(input, args),
            OfficeToolList.DeckEdit => DeckEdit(input, args),
            OfficeToolList.DeckMove => Fail(input, "This Aiko cannot move a deck between environments yet."),
            OfficeToolList.List => List(input, args),
            OfficeToolList.Show => Show(input, args),
            OfficeToolList.Focus => Focus(input, args),
            OfficeToolList.Release => Release(input, args),
            OfficeToolList.Roadmap => Roadmap(input, args),
            OfficeToolList.Add => Add(input, args),
            OfficeToolList.Edit => Edit(input, args),
            OfficeToolList.Move => Move(input, args),
            OfficeToolList.Check => Check(input, args),
            OfficeToolList.Comment => Comment(input, args),
            OfficeToolList.Block => Block(input, args, block: true),
            OfficeToolList.Unblock => Block(input, args, block: false),
            OfficeToolList.TickCriterion => TickCriterion(input, args),
            OfficeToolList.ReleaseAdd => ReleaseAdd(input, args),
            OfficeToolList.ReleaseEdit => ReleaseEdit(input, args),
            OfficeToolList.SetRelease => SetRelease(input, args),
            OfficeToolList.WaveAdd => WaveAdd(input, args),
            OfficeToolList.WaveEdit => WaveEdit(input, args),
            OfficeToolList.WaveDelete => WaveDelete(input, args),
            OfficeToolList.WaveLive => WaveLive(input, args),
            OfficeToolList.SetWave => SetWave(input, args),
            OfficeToolList.ReleasePlan => ReleasePlan(input, args),
            OfficeToolList.Ship => Ship(input, args),
            OfficeToolList.Archive => Archive(input, args),
            OfficeToolList.Delete => Delete(input, args),
            OfficeToolList.PlanDay => PlanDay(input, args),
            OfficeToolList.SessionLink => SessionLink(input, args),
            OfficeToolList.SessionNext => SessionNext(input, args),
            OfficeToolList.SessionUnlink => SessionUnlink(input),
            _ => Fail(input, $"Unknown tool {tool}."),
        };
    }

    // ---- reading ----

    private static OfficeToolOutcome Decks(OfficeServerInput input)
    {
        var office = input.Book.Office;
        var here = OfficeRefs.DeckOfFolder(office, input.Folder);
        var text = new StringBuilder();
        if (office.Decks.Count == 0)
        {
            text.Line("The Office has no decks yet. Cards without a deck go to the inbox.");
        }

        foreach (var deck in office.Decks)
        {
            var open = office.Cards.Count(c => c.Deck == deck.Code && !c.Done);
            var today = office.Cards.Count(c => c.Deck == deck.Code && c.When == Horizon.Today);
            text.Line($"{deck.Code} · {deck.Name} · {(deck.Kind == DeckKind.Area ? "area" : "product")} · {open} open, {today} in Today{(deck == here ? " · the deck of this folder" : "")}");
            if (deck.Folders.Count > 0)
            {
                text.Line("  folders: " + string.Join("; ", deck.Folders));
            }
        }

        var inbox = office.Cards.Count(c => c.Deck is null && !c.Done);
        if (inbox > 0)
        {
            text.Line($"Inbox: {inbox} open cards without a deck.");
        }

        return Say(input, text.ToString());
    }

    private static OfficeToolOutcome List(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        IEnumerable<OfficeCard> cards = office.Cards;

        if (args.Text("deck") is { } deck)
        {
            if (deck.Trim().Equals("inbox", StringComparison.OrdinalIgnoreCase))
            {
                cards = cards.Where(c => c.Deck is null);
            }
            else if (office.FindDeck(deck) is { } named)
            {
                cards = cards.Where(c => c.Deck == named.Code);
            }
            else
            {
                return NoDeck(input, deck);
            }
        }

        var when = args.Text("when")?.Trim().ToLowerInvariant() ?? "open";
        if (when == "open")
        {
            cards = cards.Where(c => !c.Done);
        }
        else if (ParseWhen(when) is { } wanted)
        {
            cards = cards.Where(c => c.When == wanted);
        }
        else if (when != "all")
        {
            return Fail(input, $"Unknown when {when}. Use open, today, tomorrow, week, later, done or all.");
        }

        if (args.Number("release") is { } release)
        {
            cards = cards.Where(c => c.Release == release);
        }

        if (args.Text("query") is { } query)
        {
            cards = cards.Where(c => c.Title.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
                || c.Description.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        var found = cards
            .OrderBy(c => c.Deck is null ? 1 : 0)
            .ThenBy(c => c.Deck, StringComparer.Ordinal)
            .ThenBy(c => c.When)
            .ThenBy(c => c.Order)
            .ThenBy(c => c.Number)
            .ToList();
        if (found.Count == 0)
        {
            return Say(input, "No cards match.");
        }

        var limit = Math.Clamp(args.Number("limit") ?? DefaultLimit, 1, 500);
        var text = new StringBuilder($"{found.Count} card{(found.Count == 1 ? "" : "s")}:\n");
        foreach (var card in found.Take(limit))
        {
            text.Line(OfficeWords.CardLine(office, card, input.Session));
        }

        if (found.Count > limit)
        {
            text.Line($"… and {found.Count - limit} more. Narrow the filter or raise the limit.");
        }

        return Say(input, text.ToString());
    }

    private static OfficeToolOutcome Show(OfficeServerInput input, OfficeArgs args)
    {
        var refs = Refs(args);
        if (refs.Count == 0)
        {
            return Fail(input, "Name at least one card in refs.");
        }

        var office = input.Book.Office;
        var parts = refs.Select(r => OfficeRefs.Find(office, r) is { } card
            ? OfficeWords.CardDetails(office, card, input.Session)
            : OfficeWords.Refusal(OfficeRefusal.NotFound, what: r)).ToList();
        var allMissing = refs.All(r => OfficeRefs.Find(office, r) is null);
        return new OfficeToolOutcome(string.Join("\n\n---\n\n", parts), allMissing, input.Book);
    }

    private static OfficeToolOutcome Focus(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        string? deck = null;
        if (args.Text("deck") is { } wanted)
        {
            if (office.FindDeck(wanted) is not { } found)
            {
                return NoDeck(input, wanted);
            }

            deck = found.Code;
        }

        var text = new StringBuilder(NormLine(input, office)).Line();
        foreach (var when in OfficeDay.Near)
        {
            var cards = OfficeDay.List(office, when).Where(c => deck is null || c.Deck == deck).ToList();
            text.Line().Line($"{OfficeWords.When(when)} ({cards.Count}):");
            if (cards.Count == 0)
            {
                text.Line("  (empty)");
            }

            foreach (var card in cards)
            {
                text.Line("  " + OfficeWords.CardLine(office, card, input.Session));
            }
        }

        if (OfficeDay.List(office, Horizon.Today).Count == 0)
        {
            text.Line().Line("Today is empty. Ask the owner what to take into it, or offer to plan the day (office_plan_day).");
        }

        return Say(input, text.ToString());
    }

    private static OfficeToolOutcome Release(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        return args.Number("release") is { } number && office.FindRelease(number) is { } release
            ? Say(input, OfficeWords.ReleaseDetails(office, release, input.Today, input.Session))
            : Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: "release " + args.Number("release")));
    }

    private static OfficeToolOutcome Roadmap(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        var wanted = args.Text("deck");
        var deck = wanted is not null ? office.FindDeck(wanted) : OfficeRefs.DeckOfFolder(office, input.Folder);
        if (deck is null)
        {
            return wanted is not null
                ? NoDeck(input, wanted)
                : Fail(input, "Name a deck: this folder belongs to none. Decks: " + DeckCodes(office) + ".");
        }

        var text = new StringBuilder($"Roadmap of {deck.Code} · {deck.Name}\n");
        foreach (var column in new[] { RoadmapColumn.ThisMonth, RoadmapColumn.NextMonth, RoadmapColumn.Later })
        {
            var releases = OfficeReleases.Column(office, column, input.Today, deck.Code);
            text.Line().Line($"{OfficeWords.Column(column)} ({releases.Count}):");
            if (releases.Count == 0)
            {
                text.Line("  (empty)");
            }

            foreach (var release in releases)
            {
                var (done, all) = OfficeReleases.Progress(office, release.Number);
                var overdue = OfficeReleases.IsOverdue(release, input.Today) ? $" · overdue, promised for {release.Month}" : "";
                text.Line($"  #{release.Number} {release.Name} · {done} of {all} cards done · criteria {release.Criteria.Count(c => c.Done)} of {release.Criteria.Count}{overdue}");
            }
        }

        return Say(input, text.ToString());
    }

    // ---- cards ----

    private static OfficeToolOutcome Add(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        var title = args.Text("title") ?? "";
        var named = args.Text("deck");

        // "inbox" names the cards without a deck, as office_list reads it.
        var inbox = named?.Trim().Equals("inbox", StringComparison.OrdinalIgnoreCase) == true;
        if (named is not null && !inbox && office.FindDeck(named) is null)
        {
            return NoDeck(input, named);
        }

        var deck = inbox ? null : named is not null ? office.FindDeck(named)!.Code : OfficeRefs.DeckOfFolder(office, input.Folder)?.Code;
        if (ParseType(args.Text("type")) is not { } type)
        {
            return Fail(input, "Unknown type. Use task, debt, idea or blocker.");
        }

        var when = ParseWhen(args.Text("when") ?? "later");
        if (when is null or Horizon.Done)
        {
            return Fail(input, "A new card goes to today, tomorrow, week or later. Add it, finish the work, then mark it done with office_move.");
        }

        if (ParseRepeat(args.Text("repeat")) is not { } repeat)
        {
            return Fail(input, "Unknown repeat. Use none, daily or weekly.");
        }

        var description = args.List("checklist").Aggregate(args.Text("description") ?? "", Checklist.Add);
        var result = OfficeCards.Add(office, deck, title, input.Now, args.Actor, description, type, when.Value, args.Number("release"));
        if (!result.Done)
        {
            return Refused(input, result, "release " + args.Number("release"));
        }

        if (repeat != CardRepeat.None)
        {
            result = OfficeDay.SetRepeat(result.Office, result.Number!.Value, repeat, input.Today) with { Number = result.Number };
        }

        var card = result.Office.FindCard(result.Number!.Value)!;
        var text = new StringBuilder($"Added {OfficeWords.CardLine(result.Office, card, input.Session)}.");
        if (named is null || inbox)
        {
            text.Append(inbox ? " It went to the inbox." : deck is null
                ? " It went to the inbox: no deck was named and this folder belongs to no deck."
                : $" It went to {deck}, the deck of this folder.");
        }

        AppendWarnings(text, OfficeText.Title(title), card.Title.Length);
        AppendWarnings(text, OfficeText.Description(card.Description, card.Type));
        return Changed(input, result.Office, text.ToString());
    }

    private static OfficeToolOutcome Edit(OfficeServerInput input, OfficeArgs args)
    {
        if (FindCard(input, args) is not { } card)
        {
            return CardNotFound(input, args);
        }

        var title = args.Text("title");
        var description = McpWire.Text(args.Element, "description");
        var typeText = args.Text("type");
        var repeatText = args.Text("repeat");
        if (title is null && description is null && typeText is null && repeatText is null)
        {
            return Fail(input, "Nothing to change: give a title, a description, a type or a repeat.");
        }

        if (repeatText is not null && ParseRepeat(repeatText) is null)
        {
            return Fail(input, "Unknown repeat. Use none, daily or weekly.");
        }

        CardType? type = null;
        if (typeText is not null)
        {
            if (ParseType(typeText) is not { } parsed)
            {
                return Fail(input, "Unknown type. Use task, debt, idea or blocker.");
            }

            type = parsed;
        }

        var result = title is null && description is null && type is null
            ? new OfficeResult(input.Book.Office, Number: card.Number)
            : OfficeCards.Edit(input.Book.Office, card.Number, title, description, type);
        if (result.Done && repeatText is not null)
        {
            result = OfficeDay.SetRepeat(result.Office, card.Number, ParseRepeat(repeatText)!.Value, input.Today);
        }

        if (!result.Done)
        {
            return Refused(input, result, OfficeRefs.Of(card));
        }

        var changed = result.Office.FindCard(card.Number)!;
        var text = new StringBuilder($"Changed {OfficeWords.CardLine(result.Office, changed, input.Session)}.");
        if (title is not null)
        {
            AppendWarnings(text, OfficeText.Title(title), changed.Title.Length);
        }

        if (description is not null || type is not null)
        {
            AppendWarnings(text, OfficeText.Description(changed.Description, changed.Type));
        }

        return Changed(input, result.Office, text.ToString());
    }

    private static OfficeToolOutcome Check(OfficeServerInput input, OfficeArgs args)
    {
        if (FindCard(input, args) is not { } card)
        {
            return CardNotFound(input, args);
        }

        var office = input.Book.Office;
        var action = args.Text("action")?.Trim().ToLowerInvariant();
        OfficeResult result;
        if (action == "add")
        {
            if (args.Text("text") is not { } text)
            {
                return Fail(input, "Give the text of the new item.");
            }

            result = OfficeCards.AddChecklistItem(office, card.Number, text);
        }
        else if (action is "tick" or "untick" or "remove")
        {
            var count = Checklist.Items(card.Description).Count;
            if (args.Number("item") is not { } item || item < 1 || item > count)
            {
                return Fail(input, count == 0
                    ? $"{OfficeRefs.Of(card)} has no checklist."
                    : $"Give an item number from 1 to {count}, as office_show numbers them.");
            }

            result = action == "remove"
                ? OfficeCards.RemoveChecklistItem(office, card.Number, item - 1)
                : OfficeCards.SetChecklistItem(office, card.Number, item - 1, action == "tick");
        }
        else
        {
            return Fail(input, "Unknown action. Use tick, untick, add or remove.");
        }

        if (!result.Done)
        {
            return Refused(input, result, OfficeRefs.Of(card));
        }

        var followed = input.Session is { } session ? OfficeSessions.Follow(result.Office, session, card.Number) : result.Office;
        return Changed(input, followed, OfficeWords.ChecklistText(followed.FindCard(card.Number)!));
    }

    private static OfficeToolOutcome Comment(OfficeServerInput input, OfficeArgs args)
    {
        if (FindCard(input, args) is not { } card)
        {
            return CardNotFound(input, args);
        }

        var body = args.Text("body") ?? "";
        var result = OfficeCards.Comment(input.Book.Office, card.Number, body, Author, input.Now);
        if (!result.Done)
        {
            return Refused(input, result, OfficeRefs.Of(card));
        }

        var text = new StringBuilder($"Comment written on {OfficeRefs.Of(card)}.");
        AppendWarnings(text, OfficeText.Comment(body));
        return Changed(input, result.Office, text.ToString());
    }

    /// Sets or takes off the block of a blocker card (D-518). The rules are OfficeCards.Block and
    /// Unblock; a missing card or a loop leaves the Office as it was.
    private static OfficeToolOutcome Block(OfficeServerInput input, OfficeArgs args, bool block)
    {
        if (FindCard(input, args) is not { } blocker)
        {
            return CardNotFound(input, args);
        }

        var refs = args.List("refs");
        if (refs.Count == 0)
        {
            return Fail(input, "Name at least one card in refs.");
        }

        var office = input.Book.Office;
        var missing = refs.Where(r => OfficeRefs.Find(office, r) is null).ToList();
        if (missing.Count > 0)
        {
            return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: string.Join(", ", missing)));
        }

        var cards = refs.Select(r => OfficeRefs.Find(office, r)!.Number).ToList();
        var result = block ? OfficeCards.Block(office, blocker.Number, cards) : OfficeCards.Unblock(office, blocker.Number, cards);
        if (!result.Done)
        {
            return Fail(input, result.Refusal == OfficeRefusal.BlockLoop
                ? $"Refused: {OfficeRefs.Of(blocker)} cannot block these cards: a card does not block itself, and blocks make no loop, also through a third card."
                : OfficeWords.Refusal(result.Refusal!.Value, result.Count, OfficeRefs.Of(blocker)));
        }

        return Changed(input, result.Office, OfficeWords.BlockChangeText(result.Office, blocker, result.Office.FindCard(blocker.Number)!));
    }

    /// One tool for the row (D-588): today, tomorrow, week, later or done. Done is refused while the
    /// checklist is open (D-480), and without a line of what changed for the person (AIKO-626): a
    /// check instead of a request. A duty that comes back needs no line, so it may go with others.
    /// A done card that moves back is open again.
    private static OfficeToolOutcome Move(OfficeServerInput input, OfficeArgs args)
    {
        if (ParseWhen(args.Text("when")) is not { } when)
        {
            return Fail(input, "Unknown when. Use today, tomorrow, week, later or done.");
        }

        var refs = Refs(args);
        if (refs.Count == 0)
        {
            return Fail(input, "Name at least one card in refs.");
        }

        var office = input.Book.Office;
        var changed = OfficeText.Line(args.Text("changed"));
        if (when == Horizon.Done && ChangedProblem(office, refs, changed) is { } missing)
        {
            return Fail(input, missing);
        }

        var moved = new List<OfficeCard>();
        var judged = new List<OfficeCard>();
        var problems = new List<string>();
        foreach (var reference in refs)
        {
            if (OfficeRefs.Find(office, reference) is not { } card)
            {
                problems.Add(OfficeWords.Refusal(OfficeRefusal.NotFound, what: reference));
                continue;
            }

            // An agent's Done waits for the judge at the end of its turn (D-603).
            var waits = when == Horizon.Done && input.JudgeWho is { } who && card.Repeat == CardRepeat.None
                && !card.Done && Checklist.Items(card.Description).Count > 0;
            var result = waits
                ? OfficeJudge.Ask(office, card.Number, input.JudgeWho!, changed, input.Now)
                : OfficeCards.Move(office, card.Number, when, input.Now, changed: card.Repeat == CardRepeat.None ? changed : null);
            if (result.Done && waits)
            {
                office = result.Office;
                judged.Add(card);
            }
            else if (result.Done)
            {
                office = result.Office;
                moved.Add(card);
            }
            else
            {
                problems.Add(CardRefusal(result, card));
            }
        }

        var text = new StringBuilder();
        if (moved.Count > 0)
        {
            text.Append($"{OfficeWords.When(when)}: ").Append(string.Join(", ", moved.Select(OfficeRefs.Of))).Line(".");
        }

        if (judged.Count > 0)
        {
            text.Append("Waits for the judge: ").Append(string.Join(", ", judged.Select(OfficeRefs.Of)))
                .Line(". At the end of your turn the judge reads the session; a card goes to Done when the session proves every item of its checklist.");
        }

        foreach (var problem in problems)
        {
            text.Line(problem);
        }

        if (when == Horizon.Done)
        {
            foreach (var number in moved.Select(c => c.Release).OfType<int>().Distinct())
            {
                AppendReleaseProgress(text, input, office, number);
            }
        }

        if (when == Horizon.Today && moved.Count > 0)
        {
            text.Append(NormLine(input, office));
        }

        return moved.Count == 0 && judged.Count == 0
            ? Fail(input, text.ToString())
            : Changed(input, office, text.ToString());
    }

    /// After a card of a release is done: how far the release is, and what to do next.
    private static void AppendReleaseProgress(StringBuilder text, OfficeServerInput input, OfficeData office, int number)
    {
        if (office.FindRelease(number) is not { } release)
        {
            return;
        }

        var (done, all) = OfficeReleases.Progress(office, number);
        text.Append($"{OfficeWords.Release(office, release)}: {done} of {all} cards done.");
        if (done == all)
        {
            text.Append($" All its cards are done: offer the owner to go through the criteria (office_release {number}). Only he ships it.");
        }
        else if (input.Session is { } session && OfficeSessions.Of(office, session)?.Release == number)
        {
            text.Append(" Take the next card with office_session_next.");
        }

        text.Line();
    }

    /// Why cards cannot be done yet: a card that does not come back needs its own line of what
    /// changed, so it is done alone and with the line. A card with open items is left to the
    /// refusal of its checklist, which says more. Null when they can go.
    private static string? ChangedProblem(OfficeData office, IReadOnlyList<string> refs, string? changed)
    {
        var needLine = refs
            .Select(reference => OfficeRefs.Find(office, reference))
            .Where(card => card is { Done: false, Repeat: CardRepeat.None } && Checklist.Open(card.Description) == 0)
            .ToList();
        return needLine.Count switch
        {
            0 => null,
            1 when changed is not null => null,
            1 => $"Say in changed, in one line for the person, what changed now that {OfficeRefs.Of(needLine[0]!)} is done: what they can do or see from today.",
            _ => $"Mark {string.Join(", ", needLine.Select(card => OfficeRefs.Of(card!)))} done one at a time: each card needs its own changed line.",
        };
    }

    // ---- releases ----

    private static OfficeToolOutcome TickCriterion(OfficeServerInput input, OfficeArgs args)
    {
        var number = args.Number("release") ?? 0;
        var criterion = args.Number("criterion") ?? 0;
        var done = args.MaybeFlag("done") ?? true;
        var now = OfficeText.Line(args.Text("now"));
        if (done && now is null)
        {
            return Fail(input, $"Say in now, in one line for the person, what they can do from today now that criterion {criterion} of release #{number} holds.");
        }

        var result = OfficeReleases.Tick(input.Book.Office, number, criterion, done, args.Actor, now);
        return result.Done
            ? Changed(input, result.Office, $"Criterion {criterion} of release #{number} is {(done ? "ticked" : "not ticked")} now.")
            : Refused(input, result, $"criterion {criterion} of release #{number}");
    }

    // ---- decks ----

    private static OfficeToolOutcome DeckAdd(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        var name = args.Text("name") ?? "";
        if (DeckLook(args) is { } wrong)
        {
            return Fail(input, wrong);
        }

        var given = args.Text("code");
        var elsewhere = Others(input).SelectMany(o => o.Office.Decks.Select(d => d.Code)).ToHashSet(StringComparer.Ordinal);
        var code = given ?? OfficeDecks.CodeFor(office, name, elsewhere) ?? "";
        var deck = new OfficeDeck
        {
            Code = code,
            Name = name,
            Kind = ParseKind(args.Text("kind")) ?? DeckKind.Product,
            Icon = args.Text("icon")?.Trim() ?? "modules",
            Color = args.Text("color")?.Trim() ?? "muted",
            Description = args.Text("description")?.Trim() ?? "",
        };
        var result = OfficeCards.AddDeck(office, deck, args.Actor, elsewhere);
        if (result.Refusal == OfficeRefusal.BadCode && given is null)
        {
            // No code was given, and the name made none: an empty name, or one with fewer than two
            // Latin letters.
            return name.Trim().Length == 0
                ? Refused(input, OfficeResult.Refused(office, OfficeRefusal.EmptyTitle), "deck")
                : Fail(input, "No free code can be made from this name. Give a code: 2 to 6 Latin letters or digits, a letter first.");
        }

        if (!result.Done)
        {
            return Refused(input, result, "deck " + code);
        }

        var made = result.Office.Decks[^1];
        return Changed(input, result.Office, $"Made the deck {DeckLine(made)}. Its code {made.Code} stays for good: the cards are numbered {made.Code}-1, {made.Code}-2 and so on.");
    }

    private static OfficeToolOutcome DeckEdit(OfficeServerInput input, OfficeArgs args)
    {
        var code = args.Text("deck") ?? "";
        var name = args.Text("name");
        var kind = args.Text("kind");
        var icon = args.Text("icon")?.Trim();
        var color = args.Text("color")?.Trim();
        var description = McpWire.Text(args.Element, "description");
        var folder = McpWire.Text(args.Element, "folder")?.Trim();
        if (name is null && kind is null && icon is null && color is null && description is null && folder is null)
        {
            return Fail(input, "Nothing to change: give a name, a kind, an icon, a colour, a description or a folder.");
        }

        if (DeckLook(args) is { } wrong)
        {
            return Fail(input, wrong);
        }

        if (folder is { Length: > 0 } && !OfficeDecks.IsFolder(folder))
        {
            return Fail(input, $"The folder {folder} is not a full path, such as C:\\Users\\me\\project or /Users/me/project.");
        }

        var result = OfficeCards.EditDeck(
            input.Book.Office,
            code,
            d => d with
            {
                Name = name ?? d.Name,
                Kind = ParseKind(kind) ?? d.Kind,
                Icon = icon ?? d.Icon,
                Color = color ?? d.Color,
                Description = description?.Trim() ?? d.Description,
                Folders = folder is null ? d.Folders : OfficeDecks.WithFolder(d.Folders, folder),
            },
            args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"The deck is {DeckLine(result.Office.FindDeck(code)!)} now.")
            : Refused(input, result, "deck " + code);
    }

    /// A kind, an icon or a colour the window does not know is a mistake of the call: it says what
    /// there is to choose from.
    private static string? DeckLook(OfficeArgs args)
    {
        if (args.Text("kind") is { } kind && ParseKind(kind) is null)
        {
            return $"No kind {kind}. A deck is a product or an area.";
        }

        if (args.Text("icon")?.Trim() is { } icon && !OfficeDecks.Icons.Contains(icon))
        {
            return $"No icon {icon}. Icons: {string.Join(", ", OfficeDecks.Icons)}.";
        }

        return args.Text("color")?.Trim() is { } color && !OfficeDecks.Colors.Contains(color)
            ? $"No colour {color}. Colours: {string.Join(", ", OfficeDecks.Colors)}."
            : null;
    }

    private static string DeckLine(OfficeDeck deck) =>
        $"{deck.Code} · {deck.Name} · {(deck.Kind == DeckKind.Area ? "area" : "product")} · icon {deck.Icon} · colour {deck.Color}"
        + (deck.Folders.Count > 0 ? " · folder " + deck.Folders[0] : "");

    private static DeckKind? ParseKind(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "product" => DeckKind.Product,
        "area" => DeckKind.Area,
        _ => null,
    };

    private static OfficeToolOutcome ReleaseAdd(OfficeServerInput input, OfficeArgs args)
    {
        var deck = args.Text("deck") ?? "";
        var name = args.Text("name") ?? "";
        var result = OfficeReleases.Add(input.Book.Office, deck, name, args.Text("goal") ?? "", args.List("criteria"), args.Actor);
        if (!result.Done)
        {
            return Refused(input, result, "deck " + deck);
        }

        var release = result.Office.FindRelease(result.Number!.Value)!;
        var text = new StringBuilder($"Made {OfficeWords.Release(result.Office, release)} in deck {release.Deck}. It stands in Later on the roadmap.");
        AppendWarnings(text, OfficeText.Title(name), release.Name.Length);
        AppendWarnings(text, OfficeText.Criteria([.. release.Criteria.Select(c => c.Text)]), release.Criteria.Count);
        return Changed(input, result.Office, text.ToString());
    }

    private static OfficeToolOutcome ReleaseEdit(OfficeServerInput input, OfficeArgs args)
    {
        var number = args.Number("release") ?? 0;
        var actor = args.Actor;
        var name = args.Text("name");
        var goal = McpWire.Text(args.Element, "goal");
        var added = args.List("addCriteria");
        var removed = args.List("removeCriteria");
        var reworded = args.Number("criterion");
        var newWords = args.Text("criterionText");
        if (name is null && goal is null && added.Count == 0 && removed.Count == 0 && reworded is null)
        {
            return Fail(input, "Nothing to change: give a name, a goal or criteria.");
        }

        if (reworded is not null && newWords is null)
        {
            return Fail(input, "Give the new words of the criterion in criterionText.");
        }

        // One change after another; any refusal leaves the release as it was.
        var steps = new List<Func<OfficeData, OfficeResult>>();
        if (name is not null || goal is not null)
        {
            steps.Add(o => OfficeReleases.Edit(o, number, actor, name, goal));
        }

        steps.AddRange(added.Select(text => (Func<OfficeData, OfficeResult>)(o => OfficeReleases.AddCriterion(o, number, text, actor))));
        if (reworded is { } id)
        {
            steps.Add(o => OfficeReleases.EditCriterion(o, number, id, newWords!, actor));
        }

        foreach (var item in removed)
        {
            if (!int.TryParse(item, NumberStyles.Integer, CultureInfo.InvariantCulture, out var criterion))
            {
                return Fail(input, $"Criterion ids are numbers; {item} is not one.");
            }

            steps.Add(o => OfficeReleases.RemoveCriterion(o, number, criterion, actor));
        }

        var office = input.Book.Office;
        foreach (var step in steps)
        {
            var result = step(office);
            if (!result.Done)
            {
                return Refused(input, result, "release " + number);
            }

            office = result.Office;
        }

        var text = new StringBuilder("Changed.\n").Append(OfficeWords.ReleaseDetails(office, office.FindRelease(number)!, input.Today, input.Session));
        if (name is not null)
        {
            AppendWarnings(text, OfficeText.Title(name), name.Trim().Length);
        }

        if (added.Count > 0 || removed.Count > 0 || reworded is not null)
        {
            var criteria = office.FindRelease(number)!.Criteria;
            AppendWarnings(text, OfficeText.Criteria([.. criteria.Select(c => c.Text)]), criteria.Count);
        }

        return Changed(input, office, text.ToString());
    }

    private static OfficeToolOutcome SetRelease(OfficeServerInput input, OfficeArgs args)
    {
        var refs = Refs(args);
        if (refs.Count == 0)
        {
            return Fail(input, "Name at least one card in refs.");
        }

        if (args.Number("release") is not { } wanted || wanted < 0)
        {
            return Fail(input, "Give the release number, or 0 to take the cards out.");
        }

        int? release = wanted == 0 ? null : wanted;
        var office = input.Book.Office;
        foreach (var reference in refs)
        {
            if (OfficeRefs.Find(office, reference) is not { } card)
            {
                return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: reference));
            }

            var result = OfficeCards.SetRelease(office, card.Number, release, args.Actor, args.Number("criterion"));
            if (!result.Done)
            {
                return Refused(input, result, release is null ? OfficeRefs.Of(card) : "release " + release);
            }

            office = result.Office;
        }

        return Changed(input, office, release is { } r
            ? $"Put into {OfficeWords.Release(office, office.FindRelease(r)!)}: {string.Join(", ", refs)}."
            : $"Taken out of their releases: {string.Join(", ", refs)}.");
    }

    // ---- waves (D-592) ----

    private static OfficeToolOutcome WaveAdd(OfficeServerInput input, OfficeArgs args)
    {
        var number = args.Number("release") ?? 0;
        var result = OfficeWaves.Add(input.Book.Office, number, args.Text("name") ?? "", args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Added wave {result.Office.FindRelease(number)!.Waves[^1].Id} · {result.Office.FindRelease(number)!.Waves[^1].Name} to release #{number}.")
            : Refused(input, result, "release #" + number);
    }

    private static OfficeToolOutcome WaveEdit(OfficeServerInput input, OfficeArgs args)
    {
        var (number, wave) = (args.Number("release") ?? 0, args.Number("wave") ?? 0);
        var result = OfficeWaves.Rename(input.Book.Office, number, wave, args.Text("name") ?? "", args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Wave {wave} of release #{number} is {result.Office.FindRelease(number)!.Waves.First(w => w.Id == wave).Name} now.")
            : Refused(input, result, $"wave {wave} of release #{number}");
    }

    private static OfficeToolOutcome WaveDelete(OfficeServerInput input, OfficeArgs args)
    {
        var (number, wave) = (args.Number("release") ?? 0, args.Number("wave") ?? 0);
        var result = OfficeWaves.Delete(input.Book.Office, number, wave, args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Deleted wave {wave} of release #{number}; its cards stay in the release without a wave.")
            : Refused(input, result, $"wave {wave} of release #{number}");
    }

    private static OfficeToolOutcome WaveLive(OfficeServerInput input, OfficeArgs args)
    {
        var (number, wave) = (args.Number("release") ?? 0, args.Number("wave") ?? 0);
        var live = args.MaybeFlag("live") ?? true;
        var result = OfficeWaves.SetLive(input.Book.Office, number, wave, live, input.Now, args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Wave {wave} of release #{number} is {(live ? "live" : "in progress")} now.")
            : Refused(input, result, $"wave {wave} of release #{number}");
    }

    private static OfficeToolOutcome SetWave(OfficeServerInput input, OfficeArgs args)
    {
        var refs = Refs(args);
        if (refs.Count == 0)
        {
            return Fail(input, "Name at least one card in refs.");
        }

        if (args.Number("wave") is not { } wanted || wanted < 0)
        {
            return Fail(input, "Give the id of a wave, or 0 to take the cards out of their wave.");
        }

        int? wave = wanted == 0 ? null : wanted;
        var office = input.Book.Office;
        foreach (var reference in refs)
        {
            if (OfficeRefs.Find(office, reference) is not { } card)
            {
                return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: reference));
            }

            var result = OfficeWaves.Put(office, card.Number, wave);
            if (!result.Done)
            {
                return result.Refusal == OfficeRefusal.OtherDeck
                    ? Fail(input, $"{OfficeRefs.Of(card)} is in no release: put it into a release first, then into a wave of it.")
                    : Refused(input, result, $"wave {wanted} of the release of {OfficeRefs.Of(card)}");
            }

            office = result.Office;
        }

        return Changed(input, office, wave is { } id
            ? $"Put into wave {id}: {string.Join(", ", refs)}."
            : $"Taken out of their waves, still in their releases: {string.Join(", ", refs)}.");
    }

    private static OfficeToolOutcome ReleasePlan(OfficeServerInput input, OfficeArgs args)
    {
        RoadmapColumn? column = args.Text("column")?.Trim().ToLowerInvariant() switch
        {
            "this_month" => RoadmapColumn.ThisMonth,
            "next_month" => RoadmapColumn.NextMonth,
            "later" => RoadmapColumn.Later,
            _ => null,
        };
        if (column is null)
        {
            return Fail(input, "Unknown column. Use this_month, next_month or later.");
        }

        var number = args.Number("release") ?? 0;
        var result = OfficeReleases.Plan(input.Book.Office, number, column.Value, input.Today, args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Release #{number} stands in {OfficeWords.Column(column.Value)} now.")
            : Refused(input, result, "release " + number);
    }

    /// The core refuses the agent always: shipping is the owner's, in the window (D-497).
    private static OfficeToolOutcome Ship(OfficeServerInput input, OfficeArgs args)
    {
        var number = args.Number("release") ?? 0;
        var result = OfficeReleases.Ship(input.Book.Office, number, input.Now, OfficeActor.AgentOnRequest);
        return result.Refusal == OfficeRefusal.OwnerOnly
            ? Fail(input, "Refused: only the owner ships a release or marks a goal reached, in the Aiko window. Go through the criteria with him (office_release), then tell him it is ready.")
            : Refused(input, result, "release " + number);
    }

    // ---- archive and delete ----

    private static OfficeToolOutcome Archive(OfficeServerInput input, OfficeArgs args)
    {
        var refs = Refs(args);
        var cards = refs.Select(r => OfficeRefs.Find(input.Book.Office, r)).ToList();
        if (refs.Count == 0 || cards.Any(c => c is null))
        {
            return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: string.Join(", ", refs.Where((_, i) => cards[i] is null))));
        }

        var result = OfficeArchiving.Archive(input.Book, cards.Select(c => c!.Number).ToList(), input.Now, args.Actor);
        return result.Done
            ? new OfficeToolOutcome($"Archived: {string.Join(", ", cards.Select(c => OfficeRefs.Of(c!)))}. The owner can bring them back from the archive in the window.", false, result.Book)
            : Fail(input, OfficeWords.Refusal(result.Refusal!.Value));
    }

    private static OfficeToolOutcome Delete(OfficeServerInput input, OfficeArgs args)
    {
        if (FindCard(input, args) is not { } card)
        {
            return CardNotFound(input, args);
        }

        var result = OfficeCards.Delete(input.Book.Office, card.Number, args.Actor);
        return result.Done
            ? Changed(input, result.Office, $"Deleted {OfficeRefs.Of(card)} · {card.Title}.")
            : Refused(input, result, OfficeRefs.Of(card));
    }

    // ---- the day ----

    private static OfficeToolOutcome PlanDay(OfficeServerInput input, OfficeArgs args)
    {
        var office = input.Book.Office;
        if (args.Flag("apply"))
        {
            return ApplyDay(input, args);
        }

        List<DayPlanOffice> offices = [new(input.Environment, office, Here: true), .. Others(input).Select(o => o with { Here = false })];
        var plan = OfficeDayPlan.Propose(offices, input.Today);
        var text = new StringBuilder($"Daily norm of {Environments(offices.Count)}: {plan.Norm}. Today holds {plan.Taken}. Free: {plan.Free}.\n");
        if (plan.Free == 0)
        {
            return Say(input, text.Append("Today is full. Ask the owner what to move out if he wants to take more.").ToString());
        }

        if (plan.Picks.Count == 0)
        {
            return Say(input, text.Append("Nothing is ready to propose: no card in This week or Later is free. Ask the owner what to take.").ToString());
        }

        text.Line("Proposal for Today:");
        foreach (var pick in plan.Picks)
        {
            var source = offices.First(o => o.Environment == pick.Environment).Office;
            var where = pick.Here ? "" : $" · in the environment {pick.Environment}, take it in a session there";
            text.Line($"  {OfficeWords.CardLine(source, pick.Card)} · {Reason(pick.Reason)}{where}");
        }

        text.Append("Show this to the owner. After he agrees, call office_plan_day with apply: true and the refs he took from this environment.");
        return Say(input, text.ToString());
    }

    private static OfficeToolOutcome ApplyDay(OfficeServerInput input, OfficeArgs args)
    {
        var refs = Refs(args);
        if (refs.Count == 0)
        {
            return Fail(input, "With apply: true, give the refs the owner took. Nothing changed.");
        }

        var office = input.Book.Office;
        var missing = refs.Where(r => OfficeRefs.Find(office, r) is null).ToList();
        if (missing.Count > 0)
        {
            return Fail(input, $"Not in the Office of this environment: {string.Join(", ", missing)}. Take those in a session of their environment. Nothing changed.");
        }

        foreach (var reference in refs)
        {
            var result = OfficeCards.Move(office, OfficeRefs.Find(office, reference)!.Number, Horizon.Today, input.Now);
            if (!result.Done)
            {
                return Fail(input, $"{reference}: {OfficeWords.Refusal(result.Refusal!.Value)} Nothing changed.");
            }

            office = result.Office;
        }

        return Changed(input, office, $"Put into Today: {string.Join(", ", refs)}.\n{NormLine(input, office)}");
    }

    // ---- the session ----

    private static OfficeToolOutcome SessionLink(OfficeServerInput input, OfficeArgs args)
    {
        if (input.Session is not { } session)
        {
            return NoSession(input);
        }

        var office = input.Book.Office;
        OfficeResult result;
        if (args.Text("ref") is { } reference)
        {
            if (OfficeRefs.Find(office, reference) is not { } card)
            {
                return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: reference));
            }

            if (card.Deck is null)
            {
                return Fail(input, $"{OfficeRefs.Of(card)} is in the inbox. Put it into a deck first (ask the owner which one).");
            }

            if (TodayFull(input, args, office, card) is { } full)
            {
                return full;
            }

            result = OfficeSessions.LinkToCard(office, session, card.Number, input.Now);
            if (!result.Done)
            {
                return Refused(input, result, OfficeRefs.Of(card));
            }
        }
        else if (args.Number("release") is { } number)
        {
            result = OfficeSessions.LinkToRelease(office, session, number, input.Now);
            if (!result.Done)
            {
                return Refused(input, result, "release " + number);
            }

            if (OfficeSessions.NextCard(result.Office, number, session) is { } next)
            {
                if (TodayFull(input, args, result.Office, next) is { } full)
                {
                    return full;
                }

                result = OfficeSessions.Take(result.Office, session, next.Number, input.Now);
            }
        }
        else
        {
            return Fail(input, "Give a release or a card ref to link this session to.");
        }

        return Changed(input, result.Office, LinkText(result.Office, session));
    }

    private static OfficeToolOutcome SessionNext(OfficeServerInput input, OfficeArgs args)
    {
        if (input.Session is not { } session)
        {
            return NoSession(input);
        }

        var office = input.Book.Office;
        if (OfficeSessions.Of(office, session) is not { } link)
        {
            return Fail(input, "This session is not linked. Link it with office_session_link first.");
        }

        if (link.Release is not { } release)
        {
            var current = link.Card is { } n && office.FindCard(n) is { } c ? OfficeRefs.Of(c) : "a card";
            return Fail(input, $"This session works on {current}, a card without a release. Link it to a release or another card to go on.");
        }

        var leaving = link.Card is { } held && office.FindCard(held) is { Done: false } open ? open : null;
        OfficeCard? next;
        if (args.Text("ref") is { } reference)
        {
            next = OfficeRefs.Find(office, reference);
            if (next is null)
            {
                return Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: reference));
            }
        }
        else
        {
            next = OfficeSessions.NextCard(office, release, session, args.Flag("other") ? link.Card : null);
        }

        if (next is null)
        {
            var (done, all) = OfficeReleases.Progress(office, release);
            return Say(input, done == all
                ? $"All {all} cards of release #{release} are done. Offer the owner to go through the criteria (office_release {release}). Only he ships it."
                : "No other card is free: the open cards of the release are held by other sessions.");
        }

        if (TodayFull(input, args, office, next) is { } full)
        {
            return full;
        }

        var result = OfficeSessions.Take(office, session, next.Number, input.Now);
        if (!result.Done)
        {
            return result.Refusal == OfficeRefusal.OtherDeck
                ? Fail(input, $"{OfficeRefs.Of(next)} is not in release #{release}, the release of this session.")
                : Refused(input, result, OfficeRefs.Of(next));
        }

        var text = new StringBuilder(next.Number == leaving?.Number
            ? $"Go on with {OfficeWords.CardLine(result.Office, next, session)}: it is not done yet."
            : $"Now: {OfficeWords.CardLine(result.Office, next, session)}.");
        if (leaving is not null && leaving.Number != next.Number)
        {
            text.Append($" Before you leave {OfficeRefs.Of(leaving)}, write a comment on it where you stopped.");
        }

        return Changed(input, result.Office, text.ToString());
    }

    private static OfficeToolOutcome SessionUnlink(OfficeServerInput input)
    {
        if (input.Session is not { } session)
        {
            return NoSession(input);
        }

        return OfficeSessions.Of(input.Book.Office, session) is null
            ? Say(input, "This session was not linked.")
            : Changed(input, OfficeSessions.Unlink(input.Book.Office, session), "Unlinked. The session goes on, and the cards stay as they are.");
    }

    private static string LinkText(OfficeData office, string session)
    {
        var link = OfficeSessions.Of(office, session)!;
        var card = link.Card is { } n ? office.FindCard(n) : null;
        if (link.Release is { } number && office.FindRelease(number) is { } release)
        {
            var (done, all) = OfficeReleases.Progress(office, number);
            var now = card is not null ? $" Now: {OfficeWords.CardLine(office, card, session)}." : " No open card is free in it.";
            return $"This session works on {OfficeWords.Release(office, release)} now: {done} of {all} cards done.{now}";
        }

        return $"This session works on {OfficeWords.CardLine(office, card!, session)}, a card without a release.";
    }

    // ---- helpers ----

    /// "Today holds 3 of the daily norm 5 of this environment; both environments: 6 of 9."
    private static string NormLine(OfficeServerInput input, OfficeData office)
    {
        var taken = OfficeDay.Today(office).Taken;
        var line = new StringBuilder($"Environment {input.Environment}: Today holds {taken} of its daily norm {office.DailyNorm}.");
        if (Others(input) is { Count: > 0 } others)
        {
            var load = OfficeDay.Load(office, others.Select(o => o.Office));
            var all = Environments(others.Count + 1);
            line.Append($" {char.ToUpperInvariant(all[0])}{all[1..]}: {load.BothTaken} of {load.BothNorm}{(load.BothOver ? ", over the norm" : "")}.");
        }
        else if (taken > office.DailyNorm)
        {
            line.Append(" That is over the norm.");
        }

        return line.ToString();
    }

    private static IReadOnlyList<DayPlanOffice> Others(OfficeServerInput input) => input.Others?.Invoke() ?? [];

    /// A card a session takes comes into Today (D-588). When Today already holds the norm, the
    /// agent asks the owner first and calls again with overNorm: true; nothing changes until then.
    private static OfficeToolOutcome? TodayFull(OfficeServerInput input, OfficeArgs args, OfficeData office, OfficeCard card) =>
        OfficeSessions.ComesIntoToday(office, card.Number) && !args.Flag("overNorm")
            && OfficeDay.Load(office, Others(input).Select(o => o.Office)).Full
            ? Fail(input, OfficeWords.Refusal(OfficeRefusal.TodayFull, what: $"{OfficeRefs.Of(card)} would come into Today. {NormLine(input, office)}"))
            : null;

    /// "this environment", "both environments" or "all 3 environments".
    private static string Environments(int count) => count switch
    {
        1 => "this environment",
        2 => "both environments",
        _ => $"all {count} environments",
    };

    private static string Reason(DayPlanReason reason) => reason switch
    {
        DayPlanReason.Week => "planned for this week",
        DayPlanReason.ReleaseThisMonth => "its release is promised this month",
        _ => "first in the queue of Later",
    };

    private static IReadOnlyList<string> Refs(OfficeArgs args)
    {
        var refs = args.List("refs");
        return refs.Count > 0 ? refs : args.List("ref");
    }

    private static OfficeCard? FindCard(OfficeServerInput input, OfficeArgs args) =>
        OfficeRefs.Find(input.Book.Office, args.Text("ref"));

    private static OfficeToolOutcome CardNotFound(OfficeServerInput input, OfficeArgs args) =>
        Fail(input, OfficeWords.Refusal(OfficeRefusal.NotFound, what: args.Text("ref") ?? "no ref given"));

    private static OfficeToolOutcome NoDeck(OfficeServerInput input, string deck) =>
        Fail(input, $"No deck {deck}. Decks: {DeckCodes(input.Book.Office)}.");

    private static OfficeToolOutcome NoSession(OfficeServerInput input) =>
        Fail(input, "This session has no Aiko session id: links work only in sessions of the Aiko terminal. Work on the card without a link.");

    private static string DeckCodes(OfficeData office) =>
        office.Decks.Count == 0 ? "none yet" : string.Join(", ", office.Decks.Select(d => d.Code));

    private static Horizon? ParseWhen(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "today" => Horizon.Today,
        "tomorrow" => Horizon.Tomorrow,
        "week" => Horizon.Week,
        "later" => Horizon.Later,
        "done" => Horizon.Done,
        _ => null,
    };

    private static CardType? ParseType(string? text) => (text?.Trim().ToLowerInvariant() ?? "task") switch
    {
        "task" => CardType.Task,
        "debt" => CardType.Debt,
        "idea" => CardType.Idea,
        "blocker" => CardType.Blocker,
        _ => null,
    };

    private static CardRepeat? ParseRepeat(string? text) => (text?.Trim().ToLowerInvariant() ?? "none") switch
    {
        "none" => CardRepeat.None,
        "daily" => CardRepeat.Daily,
        "weekly" => CardRepeat.Weekly,
        _ => null,
    };

    private static void AppendWarnings(StringBuilder text, IReadOnlyList<OfficeTextWarning> warnings, int length = 0)
    {
        foreach (var warning in warnings)
        {
            text.Append('\n').Append(OfficeWords.Warning(warning, length));
        }
    }

    private static OfficeToolOutcome Say(OfficeServerInput input, string text) => new(text.TrimEnd(), false, input.Book);

    private static OfficeToolOutcome Fail(OfficeServerInput input, string text) => new(text.TrimEnd(), true, input.Book);

    private static OfficeToolOutcome Changed(OfficeServerInput input, OfficeData office, string text) =>
        new(text.TrimEnd(), false, input.Book with { Office = office });

    private static OfficeToolOutcome Refused(OfficeServerInput input, OfficeResult result, string what) =>
        Fail(input, OfficeWords.Refusal(result.Refusal!.Value, result.Count, what));

    /// A refusal about one card, named by its reference.
    private static string CardRefusal(OfficeResult result, OfficeCard card) =>
        OfficeWords.Refusal(result.Refusal!.Value, result.Count, OfficeRefs.Of(card));
}
