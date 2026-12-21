import Foundation

/// The names, descriptions and input schemas of the Office tools. The three tools of the start of
/// a session always load; the others Claude Code may defer until the model looks for them.
public enum OfficeToolList {
    public static let decks = "office_decks"
    public static let deckAdd = "office_deck_add"
    public static let deckEdit = "office_deck_edit"
    public static let deckMove = "office_deck_move"
    public static let list = "office_list"
    public static let show = "office_show"
    public static let focus = "office_focus"
    public static let release = "office_release"
    public static let roadmap = "office_roadmap"
    public static let add = "office_add"
    public static let edit = "office_edit"
    public static let move = "office_move"
    public static let check = "office_check"
    public static let comment = "office_comment"
    public static let block = "office_block"
    public static let unblock = "office_unblock"
    public static let tickCriterion = "office_tick_criterion"
    public static let releaseAdd = "office_release_add"
    public static let releaseEdit = "office_release_edit"
    public static let setRelease = "office_set_release"
    public static let waveAdd = "office_wave_add"
    public static let waveEdit = "office_wave_edit"
    public static let waveDelete = "office_wave_delete"
    public static let waveLive = "office_wave_live"
    public static let setWave = "office_set_wave"
    public static let releasePlan = "office_release_plan"
    public static let ship = "office_ship"
    public static let archive = "office_archive"
    public static let delete = "office_delete"
    public static let planDay = "office_plan_day"
    public static let sessionLink = "office_session_link"
    public static let sessionNext = "office_session_next"
    public static let sessionUnlink = "office_session_unlink"

    private static let refHelp = "A card reference: AIKO-571, #571 or 571."

    private static let refsHelp = "Card references: AIKO-571, #571 or 571."

    private static let ownerAskedHelp =
        "True only when the owner asked for exactly this change in so many words in this conversation. Never set it on your own judgement."

    private static let ownersWord =
        " This is the owner's decision: call it only when he asked for it, and pass ownerAsked: true."

    private static let ownerAsked = McpProperty("ownerAsked", "boolean", ownerAskedHelp)

    private static let waveId = McpProperty("wave", "integer", "The id of the wave, as office_release shows it.")

    private static let ref = McpProperty("ref", "string", refHelp)

    private static let refs = McpProperty("refs", "array", refsHelp, itemType: "string")

    private static let releaseNumber = McpProperty(
        "release", "integer", "The number of a release or a goal, as office_roadmap shows it (#3 is 3).")

    /// A duty that comes back (D-471, D-507): daily goes into Today by itself, weekly into This
    /// week on Monday; none stops it.
    private static let repeatArgument = McpProperty(
        "repeat", "string",
        "A duty that comes back: daily goes into Today by itself, weekly into This week each Monday; none stops it.",
        enumValues: ["none", "daily", "weekly"])

    /// The row of a card (D-575, D-588): one field from a promise to the queue, and done at its end.
    private static let rowHelp =
        "When the card is done, one row: today (a promise, work goes), tomorrow (a forecast), week (an intent: what we end the week with), later (the queue of the deck, the order is the priority), done."

    private static let types = ["task", "debt", "idea", "blocker"]

    private static let deckKindArgument = McpProperty(
        "kind", "string",
        "A product has releases and versions; an area (family, health, operations) has goals without versions.",
        enumValues: ["product", "area"])

    private static let deckIconArgument = McpProperty(
        "icon", "string", "An icon of the deck from the set of the window.", enumValues: OfficeDecks.icons)

    private static let deckColorArgument = McpProperty(
        "color", "string", "A colour of the deck from the set of the window.", enumValues: OfficeDecks.colors)

    private static let deckDescriptionArgument = McpProperty(
        "description", "string",
        "Up to 2000 characters. First a paragraph for a person, in the owner's voice: what the project is and why he needs it. Then, after an empty line, for the agent: where the repository and documents are, the stack, the branches.")

    /// The tools that only read the Office. They say so, and Claude Code runs them in plan mode
    /// by the rule that allows them; without it every one asked while the owner planned (D-544).
    private static let readingNames: Set<String> = [decks, list, show, focus, release, roadmap]

    /// Every tool but those of the session may name the environment it works in (D-563).
    private static let environmentArgument = McpProperty(
        OfficeRoute.environmentArgument, "string",
        "The environment whose Office this call works in, as office_decks names it. Without it: the environment of the deck the call names, else the one that has the release or card number it names, else this session's. A number in two environments needs it.")

    public static let all: [McpTool] = (reading + cards + releases + day)
        .map { readingNames.contains($0.name) ? $0.onlyReading() : $0 }
        .map { tool in
            OfficeRoute.local.contains(tool.name)
                ? tool
                : McpTool(
                    tool.name, tool.description, tool.properties + [environmentArgument], tool.required,
                    alwaysLoad: tool.alwaysLoad, readOnly: tool.readOnly)
        }

    private static let reading = [
        McpTool(
            decks,
            "List the decks (projects) of the Office of every environment, under the name of each: code, name, kind, open cards and folders. Marks the deck of the folder this session runs in.",
            [], []),
        McpTool(
            deckAdd,
            "Make a deck: a product with releases or an area with goals." + ownersWord,
            [
                McpProperty("name", "string", "The name of the product or the area, as the owner calls it."),
                McpProperty(
                    "code", "string",
                    "2 to 6 Latin letters or digits, a letter first. Without it, a free code made from the name. The code stays for good: the numbers of the cards are made with it."),
                deckKindArgument.describing(deckKindArgument.description + " product by default."),
                deckIconArgument,
                deckColorArgument,
                deckDescriptionArgument,
                ownerAsked,
            ],
            ["name", "ownerAsked"]),
        McpTool(
            deckEdit,
            "Change the name, kind, icon, colour, description or folder of a deck. Its code stays." + ownersWord,
            [
                McpProperty("deck", "string", "The deck code."),
                McpProperty("name", "string", "The new name."),
                deckKindArgument,
                deckIconArgument,
                deckColorArgument,
                deckDescriptionArgument.describing(
                    "The new description; it replaces the old one whole. " + deckDescriptionArgument.description),
                McpProperty("folder", "string", "The project folder of the deck, a full path: sessions of its cards and releases start there, and the hook knows the deck in it. An empty text takes the folder away; sessions then start in the Office folder."),
                ownerAsked,
            ],
            ["deck", "ownerAsked"]),
        McpTool(
            deckMove,
            "Move a deck whole to the Office of another environment: its cards with comments and repeats, its releases and its archived cards. The code stays; the cards and releases take new numbers there, and the answer lists them." + ownersWord,
            [
                McpProperty("deck", "string", "The deck code."),
                McpProperty("to", "string", "The environment to move it to, as office_decks names it."),
                ownerAsked,
            ],
            ["deck", "to", "ownerAsked"]),
        McpTool(
            list,
            "List cards of the Office as short lines: reference, title, when, release. Without filters it lists the open cards of all decks.",
            [
                McpProperty("deck", "string", "A deck code such as AIKO, or \"inbox\" for cards without a deck."),
                McpProperty(
                    "when", "string", "Which cards: open (all but done, the default), one place of the row, or all. " + rowHelp,
                    enumValues: ["open", "today", "tomorrow", "week", "later", "done", "all"]),
                releaseNumber.describing("Only the cards of this release or goal."),
                McpProperty("query", "string", "Words to find in the title or the description."),
                McpProperty("limit", "integer", "At most this many lines, 40 by default."),
            ],
            [],
            alwaysLoad: true),
        McpTool(
            show,
            "Show whole cards: deck, type, when (today, tomorrow, this week, later, done), release, description, the numbered checklist, blockers, comments and whether a session works on it now.",
            [refs],
            ["refs"],
            alwaysLoad: true),
        McpTool(
            focus,
            "Show the near part of the row: Today (a promise), Tomorrow (a forecast) and This week (an intent, the order is the priority), with the daily norm of this environment and of both environments together.",
            [McpProperty("deck", "string", "Only the cards of this deck.")],
            [],
            alwaysLoad: true),
        McpTool(
            release,
            "Show a release or a goal: goal, criteria with their ids and ticks, roadmap column and its cards.",
            [releaseNumber], ["release"]),
        McpTool(
            roadmap,
            "Show the roadmap of a deck: releases or goals that are not shipped, in the columns This month (a promise), Next month (a forecast) and Later.",
            [McpProperty("deck", "string", "A deck code. Without it, the deck of the folder this session runs in.")],
            []),
    ]

    private static let cards = [
        McpTool(
            add,
            "Add a card. Write the title as an action, at most 50 characters; the description is one or two sentences, and the checklist has one line per result that can be checked.",
            [
                McpProperty("title", "string", "An action that starts with a verb, at most 50 characters, in the language of the deck."),
                McpProperty("deck", "string", "A deck code. Without it, the deck of the folder this session runs in, or the inbox."),
                McpProperty("description", "string", "One or two sentences: why the card exists and what to know to start."),
                McpProperty("checklist", "array", "Checklist items, one result each.", itemType: "string"),
                McpProperty("type", "string", "task by default.", enumValues: types),
                McpProperty("when", "string", "later by default. " + rowHelp, enumValues: ["today", "tomorrow", "week", "later"]),
                repeatArgument,
                releaseNumber.describing("Put the card into this release or goal." + ownersWord),
                ownerAsked,
            ],
            ["title"]),
        McpTool(
            edit,
            "Change the title, the description, the type or the repeat of a card. The description replaces the old one whole, checklist lines included: read the card first.",
            [
                ref,
                McpProperty("title", "string", "The new title, at most 50 characters."),
                McpProperty("description", "string", "The new description with its checklist lines \"- [ ] …\"."),
                McpProperty("type", "string", "The new type.", enumValues: types),
                repeatArgument,
            ],
            ["ref"]),
        McpTool(
            move,
            "Move cards along the row: today, tomorrow, week, later or done. Done is refused while the checklist has open items: tick or remove them first, and without changed: done takes one card at a time with its own line, only cards that repeat go together. A done card moved back is open again.",
            [
                refs,
                McpProperty("when", "string", rowHelp, enumValues: ["today", "tomorrow", "week", "later", "done"]),
                McpProperty("changed", "string", "For done: one line in the language of the card about what changed for the person, what they can do or see from today. Not what you did: \"Агент в любой среде видит и правит весь Офис\", not \"Добавила инструмент\". The window shows it under the title and in the feed of the release."),
            ],
            ["refs", "when"]),
        McpTool(
            check,
            "Change the checklist of a card: tick or untick an item, add one, or remove one. Items are numbered from 1 as office_show shows them.",
            [
                ref,
                McpProperty("action", "string", "What to do.", enumValues: ["tick", "untick", "add", "remove"]),
                McpProperty("item", "integer", "The number of the item, for tick, untick and remove."),
                McpProperty("text", "string", "The text of a new item, for add."),
            ],
            ["ref", "action"]),
        McpTool(
            comment,
            "Write a comment on a card: a report or where you stopped. Keep a few lines: what changed and what is left. No date in the text, the comment has its own.",
            [ref, McpProperty("body", "string", "The comment.")],
            ["ref", "body"]),
        McpTool(
            block,
            "Mark a card as a blocker of other cards: a decision or questions the work waits for. The card becomes a blocker; the cards it blocks show \"blocked\" until it is done. No card blocks itself, and blocks make no loop.",
            [ref.describing("The blocker card. " + refHelp), refs.describing("The cards it blocks. " + refsHelp)],
            ["ref", "refs"]),
        McpTool(
            unblock,
            "Take the block of a blocker off some cards, when the decision came or the link was wrong. The card stays a blocker of the rest.",
            [ref.describing("The blocker card. " + refHelp), refs.describing("The cards it no longer blocks. " + refsHelp)],
            ["ref", "refs"]),
    ]

    private static let releases = [
        McpTool(
            tickCriterion,
            "Tick an acceptance criterion of a release after you checked it yourself. Taking a tick off is the owner's decision.",
            [
                releaseNumber,
                McpProperty("criterion", "integer", "The id of the criterion, as office_release shows it."),
                McpProperty("now", "string", "Needed for a tick: one line in the language of the release about what a person can do from today now that the criterion holds. The window shows it under the criterion after «теперь:», so start in lower case and put no full stop at the end."),
                McpProperty("done", "boolean", "False takes the tick off; only with ownerAsked."),
                ownerAsked,
            ],
            ["release", "criterion"]),
        McpTool(
            releaseAdd,
            "Make a release of a product or a goal of an area, with its goal and acceptance criteria." + ownersWord,
            [
                McpProperty("deck", "string", "The deck code."),
                McpProperty(
                    "name", "string",
                    "A short name in English, like an expansion: \"Cards & Decks\". No product before a colon: the deck names it."),
                McpProperty("goal", "string", "The goal in one or two sentences."),
                McpProperty("criteria", "array", "Acceptance criteria: checks that can be done now.", itemType: "string"),
                ownerAsked,
            ],
            ["deck", "name", "ownerAsked"]),
        McpTool(
            releaseEdit,
            "Change a release or a goal: its name, goal or criteria." + ownersWord,
            [
                releaseNumber,
                McpProperty("name", "string", "The new name."),
                McpProperty("goal", "string", "The new goal."),
                McpProperty("addCriteria", "array", "New criteria.", itemType: "string"),
                McpProperty("criterion", "integer", "The id of a criterion to reword, with criterionText."),
                McpProperty("criterionText", "string", "The new words of that criterion."),
                McpProperty("removeCriteria", "array", "Ids of criteria to remove.", itemType: "integer"),
                ownerAsked,
            ],
            ["release", "ownerAsked"]),
        McpTool(
            setRelease,
            "Put cards into a release or goal of any deck of their environment, or take them out with release 0. A card may name the criterion it serves: a blocker on a criterion holds that criterion until the blocker is done." + ownersWord,
            [
                refs, releaseNumber.describing("The release or goal number, or 0 to take the cards out."),
                McpProperty("criterion", "integer", "The id of a criterion of the release, as office_release shows it. A blocker holds it."),
                ownerAsked,
            ],
            ["refs", "release", "ownerAsked"]),
        McpTool(
            waveAdd,
            "Add a wave to a release: a part of it that goes to production on its own, as \"Wave 3 of 6 is live\". A wave has a name and no criteria; the criteria stay with the release." + ownersWord,
            [releaseNumber, McpProperty("name", "string", "What the wave brings, short: \"Editors on Drafts\"."), ownerAsked],
            ["release", "name", "ownerAsked"]),
        McpTool(
            waveEdit,
            "Rename a wave of a release." + ownersWord,
            [releaseNumber, waveId, McpProperty("name", "string", "The new name."), ownerAsked],
            ["release", "wave", "name", "ownerAsked"]),
        McpTool(
            waveDelete,
            "Delete a wave of a release. Its cards stay in the release without a wave." + ownersWord,
            [releaseNumber, waveId, ownerAsked],
            ["release", "wave", "ownerAsked"]),
        McpTool(
            waveLive,
            "Mark a wave live after you checked that it is in production, or in progress again with live false.",
            [releaseNumber, waveId, McpProperty("live", "boolean", "False marks it in progress again. True by default.")],
            ["release", "wave"]),
        McpTool(
            setWave,
            "Lay cards of a release into one of its waves, move them to another wave, or take them out of their wave with wave 0; they stay in the release. Lay out the cards yourself; only making, renaming and deleting a wave need the owner.",
            [refs, waveId.describing("The id of a wave of the cards' release, as office_release shows it, or 0 to take the cards out of their wave.")],
            ["refs", "wave"]),
        McpTool(
            releasePlan,
            "Move a release or goal to a column of the roadmap: this_month, next_month or later." + ownersWord,
            [
                releaseNumber,
                McpProperty("column", "string", "The roadmap column.", enumValues: ["this_month", "next_month", "later"]),
                ownerAsked,
            ],
            ["release", "column", "ownerAsked"]),
        McpTool(
            ship,
            "Ship a release or mark a goal reached. Only the owner does this, in the Aiko window: this tool always refuses and says so.",
            [releaseNumber],
            ["release"]),
        McpTool(archive, "Move cards to the archive of their environment." + ownersWord, [refs, ownerAsked], ["refs", "ownerAsked"]),
        McpTool(delete, "Delete a card for good." + ownersWord, [ref, ownerAsked], ["ref", "ownerAsked"]),
    ]

    private static let day = [
        McpTool(
            planDay,
            "Plan the day when the owner asks for it: reads the Offices of both environments and proposes cards for Today within the sum of both daily norms. Only Today is planned, never a weekday. Without apply it changes nothing; after the owner agrees, call it with apply: true and the refs he took.",
            [
                McpProperty("apply", "boolean", "True puts the given refs into Today of this environment."),
                refs.describing("With apply: the cards the owner took, in their order. " + refsHelp),
            ],
            []),
        McpTool(
            sessionLink,
            "Link this session to a release or goal, or to one card without a release, when you and the owner agreed on the work. A card with a release links the session to its release and starts with that card. The card the session takes comes into Today; when Today already holds the daily norm, the answer says so: tell the owner.",
            [
                releaseNumber.describing("The release or goal to work on."),
                ref.describing("A card to start with. " + refHelp),
            ],
            []),
        McpTool(
            sessionNext,
            "Take the next card of the release this session works on: in the order of the row, nearest first, never a card another session holds. The card comes into Today. Before you leave an unfinished card, write a comment where you stopped.",
            [
                McpProperty("other", "boolean", "True when the owner asked for another card than the current one."),
                ref.describing("A card of the release to take instead of the next one. " + refHelp),
            ],
            []),
        McpTool(
            sessionUnlink,
            "Unlink this session from its release or card. The session goes on and the cards stay as they are.",
            [], []),
    ]
}
