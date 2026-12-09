namespace Aiko.Core.Office;

/// The names, descriptions and input schemas of the Office tools. The three tools of the start of
/// a session always load; the others Claude Code may defer until the model looks for them.
public static class OfficeToolList
{
    public const string Decks = "office_decks";
    public const string DeckAdd = "office_deck_add";
    public const string DeckEdit = "office_deck_edit";
    public const string DeckMove = "office_deck_move";
    public const string List = "office_list";
    public const string Show = "office_show";
    public const string Focus = "office_focus";
    public const string Release = "office_release";
    public const string Roadmap = "office_roadmap";
    public const string Add = "office_add";
    public const string Edit = "office_edit";
    public const string Move = "office_move";
    public const string Check = "office_check";
    public const string Comment = "office_comment";
    public const string Block = "office_block";
    public const string Unblock = "office_unblock";
    public const string TickCriterion = "office_tick_criterion";
    public const string ReleaseAdd = "office_release_add";
    public const string ReleaseEdit = "office_release_edit";
    public const string SetRelease = "office_set_release";
    public const string WaveAdd = "office_wave_add";
    public const string WaveEdit = "office_wave_edit";
    public const string WaveDelete = "office_wave_delete";
    public const string WaveLive = "office_wave_live";
    public const string SetWave = "office_set_wave";
    public const string ReleasePlan = "office_release_plan";
    public const string Ship = "office_ship";
    public const string Archive = "office_archive";
    public const string Delete = "office_delete";
    public const string PlanDay = "office_plan_day";
    public const string SessionLink = "office_session_link";
    public const string SessionNext = "office_session_next";
    public const string SessionUnlink = "office_session_unlink";

    private const string RefHelp = "A card reference: AIKO-571, #571 or 571.";

    private const string RefsHelp = "Card references: AIKO-571, #571 or 571.";

    private const string OwnerAskedHelp =
        "True only when the owner asked for exactly this change in so many words in this conversation. Never set it on your own judgement.";

    private const string OwnersWord =
        " This is the owner's decision: call it only when he asked for it, and pass ownerAsked: true.";

    private static readonly McpProperty OwnerAsked = new("ownerAsked", "boolean", OwnerAskedHelp);

    private static readonly McpProperty WaveId = new("wave", "integer", "The id of the wave, as office_release shows it.");

    private static readonly McpProperty Ref = new("ref", "string", RefHelp);

    private static readonly McpProperty OverNorm = new("overNorm", "boolean", "True only after the owner agreed to take one more card into a full Today.");

    private static readonly McpProperty Refs = new("refs", "array", RefsHelp, ItemType: "string");

    private static readonly McpProperty ReleaseNumber = new("release", "integer", "The number of a release or a goal, as office_roadmap shows it (#3 is 3).");

    /// A duty that comes back (D-471, D-507): daily goes into Today by itself, weekly into This week
    /// on Monday; none stops it.
    private static readonly McpProperty RepeatArg = new("repeat", "string", "A duty that comes back: daily goes into Today by itself, weekly into This week each Monday; none stops it.", Enum: ["none", "daily", "weekly"]);

    /// The row of a card (D-575, D-588): one field from a promise to the queue, and done at its end.
    private const string RowHelp =
        "When the card is done, one row: today (a promise, work goes), tomorrow (a forecast), week (an intent: what we end the week with), later (the queue of the deck, the order is the priority), done.";

    private static readonly McpProperty DeckKindArg = new("kind", "string", "A product has releases and versions; an area (family, health, operations) has goals without versions.", Enum: ["product", "area"]);

    private static readonly McpProperty DeckIconArg = new("icon", "string", "An icon of the deck from the set of the window.", Enum: [.. OfficeDecks.Icons]);

    private static readonly McpProperty DeckColorArg = new("color", "string", "A colour of the deck from the set of the window.", Enum: [.. OfficeDecks.Colors]);

    private static readonly McpProperty DeckDescriptionArg = new("description", "string", "Up to 2000 characters. First a paragraph for a person, in the owner's voice: what the project is and why he needs it. Then, after an empty line, for the agent: where the repository and documents are, the stack, the branches.");

    private static readonly IReadOnlyList<McpTool> Declared =
    [
        new(Decks, "List the decks (projects) of the Office of every environment, under the name of each: code, name, kind, open cards and folders. Marks the deck of the folder this session runs in.", [], []),
        new(
            DeckAdd,
            "Make a deck: a product with releases or an area with goals." + OwnersWord,
            [
                new("name", "string", "The name of the product or the area, as the owner calls it."),
                new("code", "string", "2 to 6 Latin letters or digits, a letter first. Without it, a free code made from the name. The code stays for good: the numbers of the cards are made with it."),
                DeckKindArg with { Description = DeckKindArg.Description + " product by default." },
                DeckIconArg,
                DeckColorArg,
                DeckDescriptionArg,
                OwnerAsked,
            ],
            ["name", "ownerAsked"]),
        new(
            DeckEdit,
            "Change the name, kind, icon, colour, description or folder of a deck. Its code stays." + OwnersWord,
            [
                new("deck", "string", "The deck code."),
                new("name", "string", "The new name."),
                DeckKindArg,
                DeckIconArg,
                DeckColorArg,
                DeckDescriptionArg with { Description = "The new description; it replaces the old one whole. " + DeckDescriptionArg.Description },
                new("folder", "string", "The project folder of the deck, a full path: sessions of its cards and releases start there, and the hook knows the deck in it. An empty text takes the folder away; sessions then start in the Office folder."),
                OwnerAsked,
            ],
            ["deck", "ownerAsked"]),
        new(
            DeckMove,
            "Move a deck whole to the Office of another environment: its cards with comments and repeats, its releases and its archived cards. The code stays; the cards and releases take new numbers there, and the answer lists them." + OwnersWord,
            [
                new("deck", "string", "The deck code."),
                new("to", "string", "The environment to move it to, as office_decks names it."),
                OwnerAsked,
            ],
            ["deck", "to", "ownerAsked"]),
        new(
            List,
            "List cards of the Office as short lines: reference, title, when, release. Without filters it lists the open cards of all decks.",
            [
                new("deck", "string", "A deck code such as AIKO, or \"inbox\" for cards without a deck."),
                new("when", "string", "Which cards: open (all but done, the default), one place of the row, or all. " + RowHelp, Enum: ["open", "today", "tomorrow", "week", "later", "done", "all"]),
                ReleaseNumber with { Description = "Only the cards of this release or goal." },
                new("query", "string", "Words to find in the title or the description."),
                new("limit", "integer", "At most this many lines, 40 by default."),
            ],
            [],
            AlwaysLoad: true),
        new(
            Show,
            "Show whole cards: deck, type, when (today, tomorrow, this week, later, done), release, description, the numbered checklist, blockers, comments and whether a session works on it now.",
            [Refs],
            ["refs"],
            AlwaysLoad: true),
        new(
            Focus,
            "Show the near part of the row: Today (a promise), Tomorrow (a forecast) and This week (an intent, the order is the priority), with the daily norm of this environment and of both environments together.",
            [new("deck", "string", "Only the cards of this deck.")],
            [],
            AlwaysLoad: true),
        new(Release, "Show a release or a goal: goal, criteria with their ids and ticks, roadmap column and its cards.", [ReleaseNumber], ["release"]),
        new(
            Roadmap,
            "Show the roadmap of a deck: releases or goals that are not shipped, in the columns This month (a promise), Next month (a forecast) and Later.",
            [new("deck", "string", "A deck code. Without it, the deck of the folder this session runs in.")],
            []),
        new(
            Add,
            "Add a card. Write the title as an action, at most 50 characters; the description is one or two sentences, and the checklist has one line per result that can be checked.",
            [
                new("title", "string", "An action that starts with a verb, at most 50 characters, in the language of the deck."),
                new("deck", "string", "A deck code. Without it, the deck of the folder this session runs in, or the inbox."),
                new("description", "string", "One or two sentences: why the card exists and what to know to start."),
                new("checklist", "array", "Checklist items, one result each.", ItemType: "string"),
                new("type", "string", "task by default.", Enum: ["task", "debt", "idea", "blocker"]),
                new("when", "string", "later by default. " + RowHelp, Enum: ["today", "tomorrow", "week", "later"]),
                RepeatArg,
                ReleaseNumber with { Description = "Put the card into this release or goal." + OwnersWord },
                OwnerAsked,
            ],
            ["title"]),
        new(
            Edit,
            "Change the title, the description, the type or the repeat of a card. The description replaces the old one whole, checklist lines included: read the card first.",
            [
                Ref,
                new("title", "string", "The new title, at most 50 characters."),
                new("description", "string", "The new description with its checklist lines \"- [ ] …\"."),
                new("type", "string", "The new type.", Enum: ["task", "debt", "idea", "blocker"]),
                RepeatArg,
            ],
            ["ref"]),
        new(
            Move,
            "Move cards along the row: today, tomorrow, week, later or done. Done is refused while the checklist has open items: tick or remove them first, and without changed: done takes one card at a time with its own line, only cards that repeat go together. A done card moved back is open again. In the terminal of Aiko a card with a checklist waits for the judge: at the end of your turn it checks every item against the session, and the card goes to done when the session proves them all.",
            [
                Refs,
                new("when", "string", RowHelp, Enum: ["today", "tomorrow", "week", "later", "done"]),
                new("changed", "string", "For done: one line in the language of the card about what changed for the person, what they can do or see from today. Not what you did: \"Агент в любой среде видит и правит весь Офис\", not \"Добавила инструмент\". The window shows it under the title and in the feed of the release."),
            ],
            ["refs", "when"]),
        new(
            Check,
            "Change the checklist of a card: tick or untick an item, add one, or remove one. Items are numbered from 1 as office_show shows them.",
            [
                Ref,
                new("action", "string", "What to do.", Enum: ["tick", "untick", "add", "remove"]),
                new("item", "integer", "The number of the item, for tick, untick and remove."),
                new("text", "string", "The text of a new item, for add."),
            ],
            ["ref", "action"]),
        new(
            Comment,
            "Write a comment on a card: a report or where you stopped. Keep a few lines: what changed and what is left. No date in the text, the comment has its own.",
            [Ref, new("body", "string", "The comment.")],
            ["ref", "body"]),
        new(
            Block,
            "Mark a card as a blocker of other cards: a decision or questions the work waits for. The card becomes a blocker; the cards it blocks show \"blocked\" until it is done. No card blocks itself, and blocks make no loop.",
            [Ref with { Description = "The blocker card. " + RefHelp }, Refs with { Description = "The cards it blocks. " + RefsHelp }],
            ["ref", "refs"]),
        new(
            Unblock,
            "Take the block of a blocker off some cards, when the decision came or the link was wrong. The card stays a blocker of the rest.",
            [Ref with { Description = "The blocker card. " + RefHelp }, Refs with { Description = "The cards it no longer blocks. " + RefsHelp }],
            ["ref", "refs"]),
        new(
            TickCriterion,
            "Tick an acceptance criterion of a release after you checked it yourself. Taking a tick off is the owner's decision.",
            [
                ReleaseNumber,
                new("criterion", "integer", "The id of the criterion, as office_release shows it."),
                new("now", "string", "Needed for a tick: one line in the language of the release about what a person can do from today now that the criterion holds. The window shows it under the criterion as «можно теперь»."),
                new("done", "boolean", "False takes the tick off; only with ownerAsked."),
                OwnerAsked,
            ],
            ["release", "criterion"]),
        new(
            ReleaseAdd,
            "Make a release of a product or a goal of an area, with its goal and acceptance criteria." + OwnersWord,
            [
                new("deck", "string", "The deck code."),
                new("name", "string", "A short name in English, like an expansion: \"Cards & Decks\". No product before a colon: the deck names it."),
                new("goal", "string", "The goal in one or two sentences."),
                new("criteria", "array", "Acceptance criteria: checks that can be done now.", ItemType: "string"),
                OwnerAsked,
            ],
            ["deck", "name", "ownerAsked"]),
        new(
            ReleaseEdit,
            "Change a release or a goal: its name, goal or criteria." + OwnersWord,
            [
                ReleaseNumber,
                new("name", "string", "The new name."),
                new("goal", "string", "The new goal."),
                new("addCriteria", "array", "New criteria.", ItemType: "string"),
                new("criterion", "integer", "The id of a criterion to reword, with criterionText."),
                new("criterionText", "string", "The new words of that criterion."),
                new("removeCriteria", "array", "Ids of criteria to remove.", ItemType: "integer"),
                OwnerAsked,
            ],
            ["release", "ownerAsked"]),
        new(
            SetRelease,
            "Put cards into a release or goal of any deck of their environment, or take them out with release 0. A card may name the criterion it serves: a blocker on a criterion holds that criterion until the blocker is done." + OwnersWord,
            [Refs, ReleaseNumber with { Description = "The release or goal number, or 0 to take the cards out." }, new("criterion", "integer", "The id of a criterion of the release, as office_release shows it. A blocker holds it."), OwnerAsked],
            ["refs", "release", "ownerAsked"]),
        new(
            WaveAdd,
            "Add a wave to a release: a part of it that goes to production on its own, as \"Wave 3 of 6 is live\". A wave has a name and no criteria; the criteria stay with the release." + OwnersWord,
            [ReleaseNumber, new("name", "string", "What the wave brings, short: \"Editors on Drafts\"."), OwnerAsked],
            ["release", "name", "ownerAsked"]),
        new(
            WaveEdit,
            "Rename a wave of a release." + OwnersWord,
            [ReleaseNumber, WaveId, new("name", "string", "The new name."), OwnerAsked],
            ["release", "wave", "name", "ownerAsked"]),
        new(
            WaveDelete,
            "Delete a wave of a release. Its cards stay in the release without a wave." + OwnersWord,
            [ReleaseNumber, WaveId, OwnerAsked],
            ["release", "wave", "ownerAsked"]),
        new(
            WaveLive,
            "Mark a wave live after you checked that it is in production, or in progress again with live false.",
            [ReleaseNumber, WaveId, new("live", "boolean", "False marks it in progress again. True by default.")],
            ["release", "wave"]),
        new(
            SetWave,
            "Lay cards of a release into one of its waves, move them to another wave, or take them out of their wave with wave 0; they stay in the release. Lay out the cards yourself; only making, renaming and deleting a wave need the owner.",
            [Refs, WaveId with { Description = "The id of a wave of the cards' release, as office_release shows it, or 0 to take the cards out of their wave." }],
            ["refs", "wave"]),
        new(
            ReleasePlan,
            "Move a release or goal to a column of the roadmap: this_month, next_month or later." + OwnersWord,
            [ReleaseNumber, new("column", "string", "The roadmap column.", Enum: ["this_month", "next_month", "later"]), OwnerAsked],
            ["release", "column", "ownerAsked"]),
        new(
            Ship,
            "Ship a release or mark a goal reached. Only the owner does this, in the Aiko window: this tool always refuses and says so.",
            [ReleaseNumber],
            ["release"]),
        new(Archive, "Move cards to the archive of their environment." + OwnersWord, [Refs, OwnerAsked], ["refs", "ownerAsked"]),
        new(Delete, "Delete a card for good." + OwnersWord, [Ref, OwnerAsked], ["ref", "ownerAsked"]),
        new(
            PlanDay,
            "Plan the day when the owner asks for it: reads the Offices of both environments and proposes cards for Today within the sum of both daily norms. Only Today is planned, never a weekday. Without apply it changes nothing; after the owner agrees, call it with apply: true and the refs he took.",
            [
                new("apply", "boolean", "True puts the given refs into Today of this environment."),
                Refs with { Description = "With apply: the cards the owner took, in their order. " + RefsHelp },
            ],
            []),
        new(
            SessionLink,
            "Link this session to a release or goal, or to one card without a release, when you and the owner agreed on the work. A card with a release links the session to its release and starts with that card. The card the session takes comes into Today; when Today already holds the daily norm, the tool refuses: ask the owner, then call again with overNorm: true.",
            [ReleaseNumber with { Description = "The release or goal to work on." }, Ref with { Description = "A card to start with. " + RefHelp }, OverNorm],
            []),
        new(
            SessionNext,
            "Take the next card of the release this session works on: in the order of the row, nearest first, never a card another session holds. The card comes into Today. Before you leave an unfinished card, write a comment where you stopped.",
            [
                new("other", "boolean", "True when the owner asked for another card than the current one."),
                Ref with { Description = "A card of the release to take instead of the next one. " + RefHelp },
                OverNorm,
            ],
            []),
        new(SessionUnlink, "Unlink this session from its release or card. The session goes on and the cards stay as they are.", [], []),
    ];

    /// The tools that only read the Office. They say so, and Claude Code runs them in plan mode
    /// by the rule that allows them; without it every one asked while the owner planned (D-544).
    private static readonly HashSet<string> Reading = [Decks, List, Show, Focus, Release, Roadmap];

    /// Every tool but those of the session may name the environment it works in (D-563).
    private static readonly McpProperty EnvironmentArg = new(
        OfficeRoute.EnvironmentArgument,
        "string",
        "The environment whose Office this call works in, as office_decks names it. Without it: the environment of the deck the call names, else this session's. Needed for a release of another environment: its number is known only there.");

    public static readonly IReadOnlyList<McpTool> All =
        [.. Declared
            .Select(tool => Reading.Contains(tool.Name) ? tool with { ReadOnly = true } : tool)
            .Select(tool => OfficeRoute.Local.Contains(tool.Name) ? tool : tool with { Properties = [.. tool.Properties, EnvironmentArg] })];
}
