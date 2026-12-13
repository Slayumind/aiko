namespace Aiko.Core.Office;

/// What the start hook knows about the session: the environment, the folder from the "cwd" of its
/// input, why the session started (its "source"), and the id Aiko's terminal gave it, or null
/// outside the terminal. OfficeFolder is the folder of the Office of the environment.
public sealed record OfficeStart(string Environment, string? Folder = null, string? Source = null, string? Session = null, string? OfficeFolder = null)
{
    /// The session runs in the folder of the Office itself: its work can be about any deck.
    public bool InOffice => Folder is not null && OfficeFolder is not null && FolderPaths.Same(Folder, OfficeFolder);

    /// After /compact and on resume the conversation goes on: the owner is not asked again where
    /// the work comes from (D-547). "startup", "clear" and no source start a new conversation.
    public bool GoesOn => Source is "compact" or "resume";
}

/// One part of the start text: a fixed text, or a part that fits itself into the room the fixed
/// parts leave and gives null when it has nothing to say.
public sealed record StartSection(string? Text, Func<int, string?>? FitInto)
{
    public static StartSection Fixed(string text) => new(text, null);

    public static StartSection Fitting(Func<int, string?> fit) => new(null, fit);
}

/// The text of the Office at session start, in one place (D-547): a list of sections in order with
/// one shared budget, the limit of a hook. Only sections with something to say are in the list.
public static class OfficeStartText
{
    public static string Write(OfficeData office, OfficeStart start)
    {
        var work = OfficeWorkNow.Of(office, start.Session);

        // A folder of no deck, with no card linked to the session, is likely not work of the
        // Office at all (VS Code in somebody's project): one quiet line, no question and no rules.
        // The rules are in the office skill for when the owner asks (D-601).
        if (work is null && !start.InOffice && OfficeRefs.DeckOfFolder(office, start.Folder) is null)
        {
            return Quiet(start.Environment);
        }

        var sections = new List<StartSection>
        {
            StartSection.Fixed(Intro(start.Environment)),
        };

        // Who opens a session in the folder of the Office works with the Office: nothing to ask.
        if (start.GoesOn || !start.InOffice)
        {
            sections.Add(StartSection.Fixed(Opening(start, work is not null)));
        }

        sections.Add(StartSection.Fixed(start.InOffice ? InOfficeLine : DeckLine(office, start.Folder, start.GoesOn)));
        if (work is not null)
        {
            sections.Add(StartSection.Fitting(room => OfficeWorkNow.Fit(office, work, room)));
        }
        else if (start.Session is not null)
        {
            sections.Add(StartSection.Fixed(Link));
        }

        sections.Add(StartSection.Fixed(FirstStep));
        sections.Add(StartSection.Fixed(Rules));
        return Compose(sections, MemoryBridge.HookLimit);
    }

    private const string InOfficeLine = "This is the folder of the Office itself: the work can be about any deck.";

    /// Without it the agent takes a task that sounds complete for complete, and goes to the web past
    /// the cards (D-639, D-640). The owner does not warn that a card exists.
    public const string FirstStep = "The first step of every new task of the owner, whatever it is about: look in the Office for what is already known of it (office_list with one name or word from the message at a time, when: all, then office_show). Only then the web, the files or an answer. The owner does not say that a card exists: he expects you to know. A general question or a small text, such as a translation, needs no look.";

    /// The fixed sections take their place first; each fitting section then gets the room that is
    /// left, in order. Sections are joined by line ends, which count too.
    /// A session of Aiko's terminal that is not linked yet: the agent links it as soon as the work
    /// is named, or the window never shows the release (D-607).
    public const string Link = "When the owner names a release or a card to work on, link this session to it with office_session_link at once, before the review: Aiko shows the release of a session only when it is linked.";

    public static string Compose(IReadOnlyList<StartSection> sections, int limit)
    {
        var room = limit - sections.Sum(s => s.Text?.Length ?? 0) - (sections.Count - 1);
        var parts = new List<string>();
        foreach (var section in sections)
        {
            if (section.Text is { } text)
            {
                parts.Add(text);
            }
            else if (section.FitInto!(Math.Max(room, 0)) is { } fitted)
            {
                parts.Add(fitted);
                room -= fitted.Length;
            }
        }

        return string.Join("\n", parts);
    }

    private static string Quiet(string environment) =>
        $"Aiko Office: the environment \"{environment}\" keeps its plan in decks, cards and releases. This folder belongs to no deck. If the owner asks about the plan, cards or releases, use the office_* tools and the office skill.";

    private static string Intro(string environment) =>
        $"Aiko Office: the environment \"{environment}\" has an Office of decks, cards and releases. The office_* tools read and change it: office_focus, office_list, office_show, office_add, office_move, office_check, office_comment and others.";

    /// The first question to the owner, or after a compaction the word to go on.
    private static string Opening(OfficeStart start, bool linked) =>
        !start.GoesOn
            ? "Before the work starts, ask the owner one short question: do we work from the Office or on something new?"
            : $"The conversation was compacted or resumed: do not ask again where the work comes from, go on with the work {(linked ? "below" : "of this conversation")}.";

    /// The deck of this folder and its cards for today. When the conversation goes on, the line
    /// only names them: the advice to ask or to offer would undo "do not ask again" (D-547).
    private static string DeckLine(OfficeData office, string? folder, bool goesOn)
    {
        if (OfficeRefs.DeckOfFolder(office, folder) is not { } deck)
        {
            return goesOn
                ? "This folder belongs to no deck."
                : "This folder belongs to no deck. If the owner works from the Office, ask which deck or card; office_decks lists them.";
        }

        var today = OfficeDay.Open(office, Horizon.Today)
            .Where(c => c.Deck == deck.Code)
            .ToList();
        if (today.Count == 0)
        {
            return goesOn
                ? $"This folder is the deck {deck.Code} · {deck.Name}. Nothing in it is for today."
                : $"This folder is the deck {deck.Code} · {deck.Name}. Nothing in it is for today: if the owner works from the Office, ask what to take for today.";
        }

        var cards = string.Join("; ", today.Take(OfficeBridge.StartCards).Select(c => $"{OfficeRefs.Of(c)} {c.Title}"));
        var more = today.Count > OfficeBridge.StartCards ? $" and {today.Count - OfficeBridge.StartCards} more" : "";
        var line = $"This folder is the deck {deck.Code} · {deck.Name}. Its cards for today: {cards}{more}.";
        return goesOn ? line : line + " Offer these as the work from the Office.";
    }

    /// The rules of the agent in the Office in a few lines.
    private const string Rules =
        "Rules: without asking you may tick checklist items, mark cards done, add cards, edit their text, write comments, and tick a release criterion after your own check. A card is done only when its checklist is closed.\n"
        + "The goal, criteria and cards of a release, the roadmap, archive and delete change only when the owner asked for it in so many words; then pass ownerAsked: true. Only the owner ships a release. Plan the day (office_plan_day) only when he asks.\n"
        + "The Office is the plan of the work: keep plans and task lists in cards and their checklists, not in PLAN.md, TODO files or notes of your own. Read only the cards you need (office_list, then office_show).\n"
        + "Keep texts short: a title is an action up to 50 characters, a description one or two sentences and a checklist of results with a yes or no answer. The office skill says how to write goals, criteria and cards. Do not leave an unfinished card silently: write a comment where you stopped.";
}
