import Foundation

/// What one tool call gave: the text for the model, whether it is a refusal or an error, and the
/// Office after it. Changed is false for a call that gave back the book it got, as on Windows,
/// where the server compares the two books by reference.
public struct OfficeToolOutcome: Sendable, Equatable {
    public let text: String
    public let isError: Bool
    public let book: OfficeBook
    public let changed: Bool

    public init(_ text: String, isError: Bool, book: OfficeBook, changed: Bool) {
        self.text = text
        self.isError = isError
        self.book = book
        self.changed = changed
    }
}

/// The arguments of a tool call. Numbers may come as numbers or as text ("3", "#3"), and a list
/// may come as one string: the model is not always exact, and a refusal for the form helps nobody.
public struct OfficeArgs: Sendable {
    public let object: JsonObject?

    public init(_ object: JsonObject?) {
        self.object = object
    }

    /// The text of a key when it has more than white space in it, as it was given.
    public func text(_ name: String) -> String? {
        guard let text = McpWire.text(object, name), !text.isBlankText else { return nil }
        return text
    }

    public func flag(_ name: String) -> Bool {
        McpWire.flag(object, name) == true
    }

    public func maybeFlag(_ name: String) -> Bool? {
        McpWire.flag(object, name)
    }

    public func number(_ name: String) -> Int? {
        guard let node = object?[name] else {
            return nil
        }

        if case .string(let text) = node {
            return String(text.trimmedText.drop { $0 == "#" }).integerValue
        }

        return node.int64Value.flatMap { Int32(exactly: $0) }.map(Int.init)
    }

    public func list(_ name: String) -> [String] {
        switch object?[name] {
        case .string(let text)?:
            return [text]
        case .array(let items)?:
            return items
                .compactMap { item -> String? in
                    switch item {
                    case .string(let text): return text
                    case .number(let text): return text
                    default: return nil
                    }
                }
                .filter { !$0.isBlankText }
        default:
            return []
        }
    }

    /// The owner's word (D-469): the agent says the owner asked for this change in so many words.
    public var actor: OfficeActor {
        flag("ownerAsked") ? .agentOnRequest : .agent
    }
}

/// The Office tools. Each reads its arguments, calls the Office core and says the result in plain
/// words. No rule is decided here: a refusal always comes from the core (D-469).
public enum OfficeTools {
    public static let author = "agent"
    public static let defaultLimit = 40

    public static func call(_ tool: String?, _ arguments: JsonObject?, _ input: OfficeServerInput) -> OfficeToolOutcome {
        do {
            return try dispatch(tool, OfficeArgs(arguments), input)
        } catch {
            return fail(input, OfficeServer.failedText)
        }
    }

    /// A value the tool expects to be there, as an earlier check of the same tool made sure. If a
    /// bug breaks that check, the call fails with words in place of stopping the whole server: Swift
    /// cannot catch a force unwrap, as C# catches a null reference.
    private static func sure<Value>(_ value: Value?) throws -> Value {
        guard let value else { throw OfficeToolSlip() }
        return value
    }

    private struct OfficeToolSlip: Error {}

    private static func dispatch(_ tool: String?, _ args: OfficeArgs, _ input: OfficeServerInput) throws -> OfficeToolOutcome {
        switch tool {
        case OfficeToolList.decks: return try decks(input)
        case OfficeToolList.deckAdd: return try deckAdd(input, args)
        case OfficeToolList.deckEdit: return try deckEdit(input, args)
        case OfficeToolList.deckMove: return fail(input, "This Aiko cannot move a deck between environments yet.")
        case OfficeToolList.list: return try list(input, args)
        case OfficeToolList.show: return try show(input, args)
        case OfficeToolList.focus: return try focus(input, args)
        case OfficeToolList.release: return try release(input, args)
        case OfficeToolList.roadmap: return try roadmap(input, args)
        case OfficeToolList.add: return try add(input, args)
        case OfficeToolList.edit: return try edit(input, args)
        case OfficeToolList.move: return try move(input, args)
        case OfficeToolList.check: return try check(input, args)
        case OfficeToolList.comment: return try comment(input, args)
        case OfficeToolList.block: return try block(input, args, true)
        case OfficeToolList.unblock: return try block(input, args, false)
        case OfficeToolList.tickCriterion: return try tickCriterion(input, args)
        case OfficeToolList.releaseAdd: return try releaseAdd(input, args)
        case OfficeToolList.releaseEdit: return try releaseEdit(input, args)
        case OfficeToolList.setRelease: return try setRelease(input, args)
        case OfficeToolList.waveAdd: return try waveAdd(input, args)
        case OfficeToolList.waveEdit: return try waveEdit(input, args)
        case OfficeToolList.waveDelete: return try waveDelete(input, args)
        case OfficeToolList.waveLive: return try waveLive(input, args)
        case OfficeToolList.setWave: return try setWave(input, args)
        case OfficeToolList.releasePlan: return try releasePlan(input, args)
        case OfficeToolList.ship: return try ship(input, args)
        case OfficeToolList.archive: return try archive(input, args)
        case OfficeToolList.delete: return try delete(input, args)
        case OfficeToolList.planDay: return try planDay(input, args)
        case OfficeToolList.sessionLink: return try sessionLink(input, args)
        case OfficeToolList.sessionNext: return try sessionNext(input, args)
        case OfficeToolList.sessionUnlink: return try sessionUnlink(input)
        default: return fail(input, "Unknown tool \(tool ?? "").")
        }
    }

    // ---- reading ----

    private static func decks(_ input: OfficeServerInput) throws -> OfficeToolOutcome {
        let office = input.book.office
        let here = OfficeRefs.deckOfFolder(office, input.folder)
        let text = OfficeLines()
        if office.decks.isEmpty {
            text.line("The Office has no decks yet. Cards without a deck go to the inbox.")
        }

        for deck in office.decks {
            let open = office.cards.filter { $0.deck == deck.code && !$0.done }.count
            let today = office.cards.filter { $0.deck == deck.code && $0.when == .today }.count
            let kind = deck.kind == .area ? "area" : "product"
            let mark = deck == here ? " · the deck of this folder" : ""
            text.line("\(deck.code) · \(deck.name) · \(kind) · \(open) open, \(today) in Today\(mark)")
            if !deck.folders.isEmpty {
                text.line("  folders: " + deck.folders.joined(separator: "; "))
            }
        }

        let inbox = office.cards.filter { $0.deck == nil && !$0.done }.count
        if inbox > 0 {
            text.line("Inbox: \(inbox) open cards without a deck.")
        }

        return say(input, text.text)
    }

    private static func list(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        var cards = office.cards

        if let deck = args.text("deck") {
            if deck.trimmedText.sameIgnoringCase("inbox") {
                cards = cards.filter { $0.deck == nil }
            } else if let named = office.findDeck(deck) {
                cards = cards.filter { $0.deck == named.code }
            } else {
                return noDeck(input, deck)
            }
        }

        let when = args.text("when")?.trimmedText.lowercased() ?? "open"
        if when == "open" {
            cards = cards.filter { !$0.done }
        } else if let wanted = parseWhen(when) {
            cards = cards.filter { $0.when == wanted }
        } else if when != "all" {
            return fail(input, "Unknown when \(when). Use open, today, tomorrow, week, later, done or all.")
        }

        if let release = args.number("release") {
            cards = cards.filter { $0.release == release }
        }

        if let query = args.text("query")?.trimmedText {
            cards = cards.filter { contains($0.title, query) || contains($0.description, query) }
        }

        let found = cards.inRow().stableSorted { deckOrder($0) < deckOrder($1) }
        if found.isEmpty {
            return say(input, "No cards match.")
        }

        let limit = min(max(args.number("limit") ?? defaultLimit, 1), 500)
        let text = OfficeLines("\(found.count) card\(found.count == 1 ? "" : "s"):\n")
        for card in found.prefix(limit) {
            text.line(OfficeWords.cardLine(office, card, input.session))
        }

        if found.count > limit {
            text.line("… and \(found.count - limit) more. Narrow the filter or raise the limit.")
        }

        return say(input, text.text)
    }

    private static func show(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let references = refs(args)
        if references.isEmpty {
            return fail(input, "Name at least one card in refs.")
        }

        let office = input.book.office
        let parts = references.map { reference in
            OfficeRefs.find(office, reference).map { OfficeWords.cardDetails(office, $0, input.session) }
                ?? OfficeWords.refusal(.notFound, what: reference)
        }
        let allMissing = references.allSatisfy { OfficeRefs.find(office, $0) == nil }
        return OfficeToolOutcome(parts.joined(separator: "\n\n---\n\n"), isError: allMissing, book: input.book, changed: false)
    }

    private static func focus(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        var deck: String?
        if let wanted = args.text("deck") {
            guard let found = office.findDeck(wanted) else {
                return noDeck(input, wanted)
            }

            deck = found.code
        }

        let text = OfficeLines(normLine(input, office)).line()
        for when in OfficeDay.near {
            let cards = OfficeDay.list(office, when).filter { deck == nil || $0.deck == deck }
            text.line().line("\(OfficeWords.when(when)) (\(cards.count)):")
            if cards.isEmpty {
                text.line("  (empty)")
            }

            for card in cards {
                text.line("  " + OfficeWords.cardLine(office, card, input.session))
            }
        }

        if OfficeDay.list(office, .today).isEmpty {
            text.line().line("Today is empty. Ask the owner what to take into it, or offer to plan the day (office_plan_day).")
        }

        return say(input, text.text)
    }

    private static func release(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        guard let number = args.number("release"), let release = office.findRelease(number) else {
            return fail(input, OfficeWords.refusal(.notFound, what: "release " + numberText(args.number("release"))))
        }

        return say(input, OfficeWords.releaseDetails(office, release, input.today, input.session))
    }

    private static func roadmap(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        let wanted = args.text("deck")
        let found = if let wanted { office.findDeck(wanted) } else { OfficeRefs.deckOfFolder(office, input.folder) }
        guard let deck = found else {
            if let wanted {
                return noDeck(input, wanted)
            }

            return fail(input, "Name a deck: this folder belongs to none. Decks: " + deckCodes(office) + ".")
        }

        let text = OfficeLines("Roadmap of \(deck.code) · \(deck.name)\n")
        for column in RoadmapColumn.allCases {
            let releases = OfficeReleases.column(office, column, input.today, deck: deck.code)
            text.line().line("\(OfficeWords.column(column)) (\(releases.count)):")
            if releases.isEmpty {
                text.line("  (empty)")
            }

            for release in releases {
                let (done, all) = OfficeReleases.progress(office, release.number)
                let overdue = OfficeReleases.isOverdue(release, input.today) ? " · overdue, promised for \(release.month ?? "")" : ""
                let ticked = release.criteria.filter(\.done).count
                text.line("  #\(release.number) \(release.name) · \(done) of \(all) cards done · criteria \(ticked) of \(release.criteria.count)\(overdue)")
            }
        }

        return say(input, text.text)
    }

    // ---- cards ----

    private static func add(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        let title = args.text("title") ?? ""
        let named = args.text("deck")

        // "inbox" names the cards without a deck, as office_list reads it.
        let inbox = named?.trimmedText.sameIgnoringCase("inbox") == true
        if let named, !inbox, office.findDeck(named) == nil {
            return noDeck(input, named)
        }

        let deck = inbox ? nil : try named.map { try sure(office.findDeck($0)).code } ?? OfficeRefs.deckOfFolder(office, input.folder)?.code
        guard let type = parseType(args.text("type")) else {
            return fail(input, "Unknown type. Use task, debt, idea or blocker.")
        }

        guard let when = parseWhen(args.text("when") ?? "later"), when != .done else {
            return fail(input, "A new card goes to today, tomorrow, week or later. Add it, finish the work, then mark it done with office_move.")
        }

        guard let repeats = parseRepeat(args.text("repeat")) else {
            return fail(input, "Unknown repeat. Use none, daily or weekly.")
        }

        let description = args.list("checklist").reduce(args.text("description") ?? "", Checklist.add)
        var result = OfficeCards.add(
            office, deck, title, input.now, args.actor,
            description: description, type: type, when: when, release: args.number("release"))
        if !result.done {
            return try refused(input, result, "release " + numberText(args.number("release")))
        }

        let number = try sure(result.number)
        if repeats != .none {
            result = OfficeDay.setRepeat(result.office, number, repeats, input.today)
        }

        let card = try sure(result.office.findCard(number))
        let text = OfficeLines("Added \(OfficeWords.cardLine(result.office, card, input.session)).")
        if named == nil || inbox {
            if inbox {
                text.append(" It went to the inbox.")
            } else if let deck {
                text.append(" It went to \(deck), the deck of this folder.")
            } else {
                text.append(" It went to the inbox: no deck was named and this folder belongs to no deck.")
            }
        }

        appendWarnings(text, OfficeText.title(title), card.title.unitCount)
        appendWarnings(text, OfficeText.description(card.description, card.type))
        return changed(input, result.office, text.text)
    }

    private static func edit(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let card = findCard(input, args) else {
            return cardNotFound(input, args)
        }

        let title = args.text("title")
        let description = McpWire.text(args.object, "description")
        let typeText = args.text("type")
        let repeatText = args.text("repeat")
        if title == nil && description == nil && typeText == nil && repeatText == nil {
            return fail(input, "Nothing to change: give a title, a description, a type or a repeat.")
        }

        if let repeatText, parseRepeat(repeatText) == nil {
            return fail(input, "Unknown repeat. Use none, daily or weekly.")
        }

        var type: CardType?
        if let typeText {
            guard let parsed = parseType(typeText) else {
                return fail(input, "Unknown type. Use task, debt, idea or blocker.")
            }

            type = parsed
        }

        var result = title == nil && description == nil && type == nil
            ? OfficeResult(input.book.office, number: card.number)
            : OfficeCards.edit(input.book.office, card.number, title: title, description: description, type: type)
        if result.done, let repeatText {
            result = OfficeDay.setRepeat(result.office, card.number, try sure(parseRepeat(repeatText)), input.today)
        }

        if !result.done {
            return try refused(input, result, OfficeRefs.of(card))
        }

        let after = try sure(result.office.findCard(card.number))
        let text = OfficeLines("Changed \(OfficeWords.cardLine(result.office, after, input.session)).")
        if let title {
            appendWarnings(text, OfficeText.title(title), after.title.unitCount)
        }

        if description != nil || type != nil {
            appendWarnings(text, OfficeText.description(after.description, after.type))
        }

        return changed(input, result.office, text.text)
    }

    private static func check(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let card = findCard(input, args) else {
            return cardNotFound(input, args)
        }

        let office = input.book.office
        let action = args.text("action")?.trimmedText.lowercased()
        let result: OfficeResult
        switch action {
        case "add":
            guard let text = args.text("text") else {
                return fail(input, "Give the text of the new item.")
            }

            result = OfficeCards.addChecklistItem(office, card.number, text)
        case "tick", "untick", "remove":
            let count = Checklist.items(card.description).count
            guard let item = args.number("item"), item >= 1, item <= count else {
                return fail(input, count == 0
                    ? "\(OfficeRefs.of(card)) has no checklist."
                    : "Give an item number from 1 to \(count), as office_show numbers them.")
            }

            result = action == "remove"
                ? OfficeCards.removeChecklistItem(office, card.number, item - 1)
                : OfficeCards.setChecklistItem(office, card.number, item - 1, action == "tick")
        default:
            return fail(input, "Unknown action. Use tick, untick, add or remove.")
        }

        guard result.done else {
            return try refused(input, result, OfficeRefs.of(card))
        }

        let followed = input.session.map { OfficeSessions.follow(result.office, $0, card.number) } ?? result.office
        return try changed(input, followed, OfficeWords.checklistText(sure(followed.findCard(card.number))))
    }

    private static func comment(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let card = findCard(input, args) else {
            return cardNotFound(input, args)
        }

        let body = args.text("body") ?? ""
        let result = OfficeCards.comment(input.book.office, card.number, body, author, input.now)
        if !result.done {
            return try refused(input, result, OfficeRefs.of(card))
        }

        let text = OfficeLines("Comment written on \(OfficeRefs.of(card)).")
        appendWarnings(text, OfficeText.comment(body))
        return changed(input, result.office, text.text)
    }

    /// Sets or takes off the block of a blocker card (D-518). The rules are OfficeCards.block and
    /// unblock; a missing card or a loop leaves the Office as it was.
    private static func block(_ input: OfficeServerInput, _ args: OfficeArgs, _ block: Bool) throws -> OfficeToolOutcome {
        guard let blocker = findCard(input, args) else {
            return cardNotFound(input, args)
        }

        let references = args.list("refs")
        if references.isEmpty {
            return fail(input, "Name at least one card in refs.")
        }

        let office = input.book.office
        let missing = references.filter { OfficeRefs.find(office, $0) == nil }
        if !missing.isEmpty {
            return fail(input, OfficeWords.refusal(.notFound, what: missing.joined(separator: ", ")))
        }

        let cards = try references.map { try sure(OfficeRefs.find(office, $0)).number }
        let result = block ? OfficeCards.block(office, blocker.number, cards) : OfficeCards.unblock(office, blocker.number, cards)
        if !result.done {
            return fail(input, result.refusal == .blockLoop
                ? "Refused: \(OfficeRefs.of(blocker)) cannot block these cards: a card does not block itself, and blocks make no loop, also through a third card."
                : OfficeWords.refusal(try sure(result.refusal), result.count, what: OfficeRefs.of(blocker)))
        }

        return changed(input, result.office, OfficeWords.blockChangeText(result.office, blocker, try sure(result.office.findCard(blocker.number))))
    }

    /// One tool for the row (D-588): today, tomorrow, week, later or done. Done is refused while the
    /// checklist is open (D-480), and without a line of what changed for the person (AIKO-626): a
    /// check instead of a request. A duty that comes back needs no line, so it may go with others.
    /// A done card that moves back is open again.
    private static func move(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let when = parseWhen(args.text("when")) else {
            return fail(input, "Unknown when. Use today, tomorrow, week, later or done.")
        }

        let references = refs(args)
        if references.isEmpty {
            return fail(input, "Name at least one card in refs.")
        }

        var office = input.book.office
        let line = OfficeText.line(args.text("changed"))
        if when == .done, let missing = changedProblem(office, references, line) {
            return fail(input, missing)
        }

        var moved: [OfficeCard] = []
        var problems: [String] = []
        for reference in references {
            guard let card = OfficeRefs.find(office, reference) else {
                problems.append(OfficeWords.refusal(.notFound, what: reference))
                continue
            }

            let result = OfficeCards.move(office, card.number, when, input.now, changed: card.repeats == .none ? line : nil)
            if result.done {
                office = result.office
                moved.append(card)
            } else {
                try problems.append(cardRefusal(result, card))
            }
        }

        let text = OfficeLines()
        if !moved.isEmpty {
            text.line("\(OfficeWords.when(when)): \(moved.map(OfficeRefs.of).joined(separator: ", ")).")
        }

        for problem in problems {
            text.line(problem)
        }

        if when == .done {
            var releases: [Int] = []
            for number in moved.compactMap(\.release) where !releases.contains(number) {
                releases.append(number)
                appendReleaseProgress(text, input, office, number)
            }
        }

        if when == .today && !moved.isEmpty {
            text.append(normLine(input, office))
        }

        return moved.isEmpty ? fail(input, text.text) : changed(input, office, text.text)
    }

    /// After a card of a release is done: how far the release is, and what to do next.
    private static func appendReleaseProgress(_ text: OfficeLines, _ input: OfficeServerInput, _ office: OfficeData, _ number: Int) {
        guard let release = office.findRelease(number) else {
            return
        }

        let (done, all) = OfficeReleases.progress(office, number)
        text.append("\(OfficeWords.release(office, release)): \(done) of \(all) cards done.")
        if done == all {
            text.append(" All its cards are done: offer the owner to go through the criteria (office_release \(number)). Only he ships it.")
        } else if let session = input.session, OfficeSessions.of(office, session)?.release == number {
            text.append(" Take the next card with office_session_next.")
        }

        text.line()
    }

    /// Why cards cannot be done yet: a card that does not come back needs its own line of what
    /// changed, so it is done alone and with the line. A card with open items is left to the
    /// refusal of its checklist, which says more. Nil when they can go.
    private static func changedProblem(_ office: OfficeData, _ references: [String], _ line: String?) -> String? {
        let needLine = references
            .compactMap { OfficeRefs.find(office, $0) }
            .filter { !$0.done && $0.repeats == .none && Checklist.open($0.description) == 0 }
        if needLine.isEmpty || (needLine.count == 1 && line != nil) {
            return nil
        }

        return needLine.count == 1
            ? "Say in changed, in one line for the person, what changed now that \(OfficeRefs.of(needLine[0])) is done: what they can do or see from today."
            : "Mark \(needLine.map(OfficeRefs.of).joined(separator: ", ")) done one at a time: each card needs its own changed line."
    }

    // ---- releases ----

    private static func tickCriterion(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let number = args.number("release") ?? 0
        let criterion = args.number("criterion") ?? 0
        let done = args.maybeFlag("done") ?? true
        let now = OfficeText.line(args.text("now"))
        if done && now == nil {
            return fail(input, "Say in now, in one line for the person, what they can do from today now that criterion \(criterion) of release #\(number) holds.")
        }

        let result = OfficeReleases.tick(input.book.office, number, criterion, done, args.actor, now: now)
        return try result.done
            ? changed(input, result.office, "Criterion \(criterion) of release #\(number) is \(done ? "ticked" : "not ticked") now.")
            : refused(input, result, "criterion \(criterion) of release #\(number)")
    }

    // ---- decks ----

    private static func deckAdd(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let office = input.book.office
        let name = args.text("name") ?? ""
        if let wrong = deckLook(args) {
            return fail(input, wrong)
        }

        let given = args.text("code")
        let elsewhere = Set(others(input).flatMap { $0.office.decks.map(\.code) })
        let code = given ?? OfficeDecks.codeFor(office, name, elsewhere: elsewhere) ?? ""
        var deck = OfficeDeck(code: code, name: name)
        deck.kind = parseKind(args.text("kind")) ?? .product
        deck.icon = args.text("icon")?.trimmedText ?? "modules"
        deck.color = args.text("color")?.trimmedText ?? "muted"
        deck.description = args.text("description")?.trimmedText ?? ""
        let result = OfficeCards.addDeck(office, deck, args.actor, elsewhere: elsewhere)
        if result.refusal == .badCode && given == nil {
            // No code was given, and the name made none: an empty name, or one with fewer than two
            // Latin letters.
            if name.trimmedText.isEmpty {
                return try refused(input, .refused(office, .emptyTitle), "deck")
            }

            return fail(input, "No free code can be made from this name. Give a code: 2 to 6 Latin letters or digits, a letter first.")
        }

        if !result.done {
            return try refused(input, result, "deck " + code)
        }

        let made = try sure(result.office.decks.last)
        return changed(
            input, result.office,
            "Made the deck \(deckLine(made)). Its code \(made.code) stays for good: the cards are numbered \(made.code)-1, \(made.code)-2 and so on.")
    }

    private static func deckEdit(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let code = args.text("deck") ?? ""
        let name = args.text("name")
        let kind = args.text("kind")
        let icon = args.text("icon")?.trimmedText
        let color = args.text("color")?.trimmedText
        let description = McpWire.text(args.object, "description")
        let folder = McpWire.text(args.object, "folder")?.trimmedText
        if name == nil && kind == nil && icon == nil && color == nil && description == nil && folder == nil {
            return fail(input, "Nothing to change: give a name, a kind, an icon, a colour, a description or a folder.")
        }

        if let wrong = deckLook(args) {
            return fail(input, wrong)
        }

        if let folder, !folder.isEmpty, !OfficeDecks.isFolder(folder) {
            return fail(input, "The folder \(folder) is not a full path, such as C:\\Users\\me\\project or /Users/me/project.")
        }

        let result = OfficeCards.editDeck(input.book.office, code, args.actor) { deck in
            deck.with {
                $0.name = name ?? deck.name
                $0.kind = parseKind(kind) ?? deck.kind
                $0.icon = icon ?? deck.icon
                $0.color = color ?? deck.color
                $0.description = description?.trimmedText ?? deck.description
                $0.folders = folder.map { OfficeDecks.withFolder(deck.folders, $0) } ?? deck.folders
            }
        }
        if !result.done {
            return try refused(input, result, "deck " + code)
        }

        let deck = try sure(result.office.findDeck(code))
        return changed(input, result.office, "The deck is \(deckLine(deck)) now.")
    }

    /// A kind, an icon or a colour the window does not know is a mistake of the call: it says what
    /// there is to choose from.
    private static func deckLook(_ args: OfficeArgs) -> String? {
        if let kind = args.text("kind"), parseKind(kind) == nil {
            return "No kind \(kind). A deck is a product or an area."
        }

        if let icon = args.text("icon")?.trimmedText, !OfficeDecks.icons.contains(icon) {
            return "No icon \(icon). Icons: \(OfficeDecks.icons.joined(separator: ", "))."
        }

        if let color = args.text("color")?.trimmedText, !OfficeDecks.colors.contains(color) {
            return "No colour \(color). Colours: \(OfficeDecks.colors.joined(separator: ", "))."
        }

        return nil
    }

    private static func deckLine(_ deck: OfficeDeck) -> String {
        "\(deck.code) · \(deck.name) · \(deck.kind == .area ? "area" : "product") · icon \(deck.icon) · colour \(deck.color)"
            + (deck.folders.first.map { " · folder " + $0 } ?? "")
    }

    private static func parseKind(_ text: String?) -> DeckKind? {
        switch text?.trimmedText.lowercased() {
        case "product": return .product
        case "area": return .area
        default: return nil
        }
    }

    private static func releaseAdd(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let deck = args.text("deck") ?? ""
        let name = args.text("name") ?? ""
        let result = OfficeReleases.add(input.book.office, deck, name, args.text("goal") ?? "", args.list("criteria"), args.actor)
        if !result.done {
            return try refused(input, result, "deck " + deck)
        }

        let release = try sure(result.office.findRelease(try sure(result.number)))
        let text = OfficeLines("Made \(OfficeWords.release(result.office, release)) in deck \(release.deck). It stands in Later on the roadmap.")
        appendWarnings(text, OfficeText.title(name), release.name.unitCount)
        appendWarnings(text, OfficeText.criteria(release.criteria.map(\.text)), release.criteria.count)
        return changed(input, result.office, text.text)
    }

    private static func releaseEdit(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let number = args.number("release") ?? 0
        let actor = args.actor
        let name = args.text("name")
        let goal = McpWire.text(args.object, "goal")
        let added = args.list("addCriteria")
        let removed = args.list("removeCriteria")
        let reworded = args.number("criterion")
        let newWords = args.text("criterionText")
        if name == nil && goal == nil && added.isEmpty && removed.isEmpty && reworded == nil {
            return fail(input, "Nothing to change: give a name, a goal or criteria.")
        }

        if reworded != nil && newWords == nil {
            return fail(input, "Give the new words of the criterion in criterionText.")
        }

        // One change after another; any refusal leaves the release as it was.
        var steps: [(OfficeData) -> OfficeResult] = []
        if name != nil || goal != nil {
            steps.append { OfficeReleases.edit($0, number, actor, name: name, goal: goal) }
        }

        steps += added.map { text in { OfficeReleases.addCriterion($0, number, text, actor) } }
        if let reworded, let newWords {
            steps.append { OfficeReleases.editCriterion($0, number, reworded, newWords, actor) }
        }

        for item in removed {
            guard let criterion = item.integerValue else {
                return fail(input, "Criterion ids are numbers; \(item) is not one.")
            }

            steps.append { OfficeReleases.removeCriterion($0, number, criterion, actor) }
        }

        var office = input.book.office
        for step in steps {
            let result = step(office)
            if !result.done {
                return try refused(input, result, "release \(number)")
            }

            office = result.office
        }

        let text = OfficeLines("Changed.\n").append(OfficeWords.releaseDetails(office, try sure(office.findRelease(number)), input.today, input.session))
        if let name {
            appendWarnings(text, OfficeText.title(name), name.trimmedText.unitCount)
        }

        if !added.isEmpty || !removed.isEmpty || reworded != nil {
            let criteria = try sure(office.findRelease(number)).criteria
            appendWarnings(text, OfficeText.criteria(criteria.map(\.text)), criteria.count)
        }

        return changed(input, office, text.text)
    }

    private static func setRelease(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let references = refs(args)
        if references.isEmpty {
            return fail(input, "Name at least one card in refs.")
        }

        guard let wanted = args.number("release"), wanted >= 0 else {
            return fail(input, "Give the release number, or 0 to take the cards out.")
        }

        let release = wanted == 0 ? nil : wanted
        var office = input.book.office
        for reference in references {
            guard let card = OfficeRefs.find(office, reference) else {
                return fail(input, OfficeWords.refusal(.notFound, what: reference))
            }

            let result = OfficeCards.setRelease(office, card.number, release, args.actor, criterion: args.number("criterion"))
            if !result.done {
                return try refused(input, result, release.map { "release \($0)" } ?? OfficeRefs.of(card))
            }

            office = result.office
        }

        let names = references.joined(separator: ", ")
        return changed(input, office, try release.map { "Put into \(OfficeWords.release(office, try sure(office.findRelease($0)))): \(names)." }
            ?? "Taken out of their releases: \(names).")
    }

    // ---- waves (D-592) ----

    private static func waveAdd(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let number = args.number("release") ?? 0
        let result = OfficeWaves.add(input.book.office, number, args.text("name") ?? "", args.actor)
        if !result.done {
            return try refused(input, result, "release #\(number)")
        }

        let wave = try sure(result.office.findRelease(number)?.waves.last)
        return changed(input, result.office, "Added wave \(wave.id) · \(wave.name) to release #\(number).")
    }

    private static func waveEdit(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let (number, wave) = (args.number("release") ?? 0, args.number("wave") ?? 0)
        let result = OfficeWaves.rename(input.book.office, number, wave, args.text("name") ?? "", args.actor)
        if !result.done {
            return try refused(input, result, "wave \(wave) of release #\(number)")
        }

        let renamed = try sure(result.office.findRelease(number)?.waves.first { $0.id == wave })
        return changed(input, result.office, "Wave \(wave) of release #\(number) is \(renamed.name) now.")
    }

    private static func waveDelete(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let (number, wave) = (args.number("release") ?? 0, args.number("wave") ?? 0)
        let result = OfficeWaves.delete(input.book.office, number, wave, args.actor)
        return try result.done
            ? changed(input, result.office, "Deleted wave \(wave) of release #\(number); its cards stay in the release without a wave.")
            : refused(input, result, "wave \(wave) of release #\(number)")
    }

    private static func waveLive(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let (number, wave) = (args.number("release") ?? 0, args.number("wave") ?? 0)
        let live = args.maybeFlag("live") ?? true
        let result = OfficeWaves.setLive(input.book.office, number, wave, live, input.now, args.actor)
        return try result.done
            ? changed(input, result.office, "Wave \(wave) of release #\(number) is \(live ? "live" : "in progress") now.")
            : refused(input, result, "wave \(wave) of release #\(number)")
    }

    private static func setWave(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let references = refs(args)
        if references.isEmpty {
            return fail(input, "Name at least one card in refs.")
        }

        guard let wanted = args.number("wave"), wanted >= 0 else {
            return fail(input, "Give the id of a wave, or 0 to take the cards out of their wave.")
        }

        var office = input.book.office
        for reference in references {
            guard let card = OfficeRefs.find(office, reference) else {
                return fail(input, OfficeWords.refusal(.notFound, what: reference))
            }

            let result = OfficeWaves.put(office, card.number, wanted == 0 ? nil : wanted)
            if !result.done {
                return try result.refusal == .otherDeck
                    ? fail(input, "\(OfficeRefs.of(card)) is in no release: put it into a release first, then into a wave of it.")
                    : refused(input, result, "wave \(wanted) of the release of \(OfficeRefs.of(card))")
            }

            office = result.office
        }

        let names = references.joined(separator: ", ")
        return changed(input, office, wanted == 0
            ? "Taken out of their waves, still in their releases: \(names)."
            : "Put into wave \(wanted): \(names).")
    }

    private static func releasePlan(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let column: RoadmapColumn
        switch args.text("column")?.trimmedText.lowercased() {
        case "this_month": column = .thisMonth
        case "next_month": column = .nextMonth
        case "later": column = .later
        default: return fail(input, "Unknown column. Use this_month, next_month or later.")
        }

        let number = args.number("release") ?? 0
        let result = OfficeReleases.plan(input.book.office, number, column, input.today, args.actor)
        return try result.done
            ? changed(input, result.office, "Release #\(number) stands in \(OfficeWords.column(column)) now.")
            : refused(input, result, "release \(number)")
    }

    /// The core refuses the agent always: shipping is the owner's, in the window (D-497).
    private static func ship(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let number = args.number("release") ?? 0
        let result = OfficeReleases.ship(input.book.office, number, input.now, .agentOnRequest)
        return try result.refusal == .ownerOnly
            ? fail(input, "Refused: only the owner ships a release or marks a goal reached, in the Aiko window. Go through the criteria with him (office_release), then tell him it is ready.")
            : refused(input, result, "release \(number)")
    }

    // ---- archive and delete ----

    private static func archive(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let references = refs(args)
        let cards = references.map { OfficeRefs.find(input.book.office, $0) }
        if references.isEmpty || cards.contains(where: { $0 == nil }) {
            let missing = zip(references, cards).filter { $0.1 == nil }.map(\.0)
            return fail(input, OfficeWords.refusal(.notFound, what: missing.joined(separator: ", ")))
        }

        let found = cards.compactMap { $0 }
        let result = OfficeArchiving.archive(input.book, found.map(\.number), input.now, args.actor)
        guard result.done else {
            return fail(input, OfficeWords.refusal(try sure(result.refusal)))
        }

        let names = found.map(OfficeRefs.of).joined(separator: ", ")
        return OfficeToolOutcome(
            "Archived: \(names). The owner can bring them back from the archive in the window.",
            isError: false, book: result.book, changed: true)
    }

    private static func delete(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let card = findCard(input, args) else {
            return cardNotFound(input, args)
        }

        let result = OfficeCards.delete(input.book.office, card.number, args.actor)
        return try result.done
            ? changed(input, result.office, "Deleted \(OfficeRefs.of(card)) · \(card.title).")
            : refused(input, result, OfficeRefs.of(card))
    }

    // ---- the day ----

    private static func planDay(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        if args.flag("apply") {
            return try applyDay(input, args)
        }

        let offices = [DayPlanOffice(input.environment, input.book.office, here: true)]
            + others(input).map { DayPlanOffice($0.environment, $0.office, here: false) }
        let plan = OfficeDayPlan.propose(offices, input.today)
        let text = OfficeLines(
            "Daily norm of \(environments(offices.count)): \(plan.norm). Today holds \(plan.taken). Free: \(plan.free).\n")
        if plan.free == 0 {
            return say(input, text.append("Today is full. Ask the owner what to move out if he wants to take more.").text)
        }

        if plan.picks.isEmpty {
            return say(input, text.append("Nothing is ready to propose: no card in This week or Later is free. Ask the owner what to take.").text)
        }

        text.line("Proposal for Today:")
        for pick in plan.picks {
            let source = offices.first { $0.environment == pick.environment }!.office
            let place = pick.here ? "" : " · in the environment \(pick.environment), take it in a session there"
            text.line("  \(OfficeWords.cardLine(source, pick.card)) · \(reason(pick.reason))\(place)")
        }

        text.append("Show this to the owner. After he agrees, call office_plan_day with apply: true and the refs he took from this environment.")
        return say(input, text.text)
    }

    private static func applyDay(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        let references = refs(args)
        if references.isEmpty {
            return fail(input, "With apply: true, give the refs the owner took. Nothing changed.")
        }

        var office = input.book.office
        let missing = references.filter { OfficeRefs.find(office, $0) == nil }
        if !missing.isEmpty {
            return fail(input, "Not in the Office of this environment: \(missing.joined(separator: ", ")). Take those in a session of their environment. Nothing changed.")
        }

        for reference in references {
            let result = OfficeCards.move(office, try sure(OfficeRefs.find(office, reference)).number, .today, input.now)
            if !result.done {
                return fail(input, "\(reference): \(OfficeWords.refusal(try sure(result.refusal))) Nothing changed.")
            }

            office = result.office
        }

        return changed(input, office, "Put into Today: \(references.joined(separator: ", ")).\n\(normLine(input, office))")
    }

    // ---- the session ----

    private static func sessionLink(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let session = input.session else {
            return noSession(input)
        }

        let office = input.book.office
        var result: OfficeResult
        var warning: String?
        if let reference = args.text("ref") {
            guard let card = OfficeRefs.find(office, reference) else {
                return fail(input, OfficeWords.refusal(.notFound, what: reference))
            }

            if card.deck == nil {
                return fail(input, "\(OfficeRefs.of(card)) is in the inbox. Put it into a deck first (ask the owner which one).")
            }

            warning = overNorm(input, office, card)
            result = OfficeSessions.linkToCard(office, session, card.number, input.now)
            if !result.done {
                return try refused(input, result, OfficeRefs.of(card))
            }
        } else if let number = args.number("release") {
            result = OfficeSessions.linkToRelease(office, session, number, input.now)
            if !result.done {
                return try refused(input, result, "release \(number)")
            }

            if let next = OfficeSessions.nextCard(result.office, number, session) {
                warning = overNorm(input, result.office, next)
                result = OfficeSessions.take(result.office, session, next.number, input.now)
            }
        } else {
            return fail(input, "Give a release or a card ref to link this session to.")
        }

        return try changed(input, result.office, linkText(result.office, session) + (warning.map { "\n" + $0 } ?? ""))
    }

    private static func sessionNext(_ input: OfficeServerInput, _ args: OfficeArgs) throws -> OfficeToolOutcome {
        guard let session = input.session else {
            return noSession(input)
        }

        let office = input.book.office
        guard let link = OfficeSessions.of(office, session) else {
            return fail(input, "This session is not linked. Link it with office_session_link first.")
        }

        guard let release = link.release else {
            let current = link.card.flatMap { office.findCard($0) }.map(OfficeRefs.of) ?? "a card"
            return fail(input, "This session works on \(current), a card without a release. Link it to a release or another card to go on.")
        }

        let leaving = link.card.flatMap { office.findCard($0) }.flatMap { $0.done ? nil : $0 }
        let next: OfficeCard?
        if let reference = args.text("ref") {
            guard let named = OfficeRefs.find(office, reference) else {
                return fail(input, OfficeWords.refusal(.notFound, what: reference))
            }

            next = named
        } else {
            next = OfficeSessions.nextCard(office, release, session, skip: args.flag("other") ? link.card : nil)
        }

        guard let next else {
            let (done, all) = OfficeReleases.progress(office, release)
            return say(input, done == all
                ? "All \(all) cards of release #\(release) are done. Offer the owner to go through the criteria (office_release \(release)). Only he ships it."
                : "No other card is free: the open cards of the release are held by other sessions.")
        }

        let warning = overNorm(input, office, next)
        let result = OfficeSessions.take(office, session, next.number, input.now)
        if !result.done {
            return try result.refusal == .otherDeck
                ? fail(input, "\(OfficeRefs.of(next)) is not in release #\(release), the release of this session.")
                : refused(input, result, OfficeRefs.of(next))
        }

        let line = OfficeWords.cardLine(result.office, next, session)
        let text = OfficeLines(next.number == leaving?.number ? "Go on with \(line): it is not done yet." : "Now: \(line).")
        if let leaving, leaving.number != next.number {
            text.append(" Before you leave \(OfficeRefs.of(leaving)), write a comment on it where you stopped.")
        }

        if let warning {
            text.append("\n" + warning)
        }

        return changed(input, result.office, text.text)
    }

    private static func sessionUnlink(_ input: OfficeServerInput) throws -> OfficeToolOutcome {
        guard let session = input.session else {
            return noSession(input)
        }

        return OfficeSessions.of(input.book.office, session) == nil
            ? say(input, "This session was not linked.")
            : changed(input, OfficeSessions.unlink(input.book.office, session), "Unlinked. The session goes on, and the cards stay as they are.")
    }

    private static func linkText(_ office: OfficeData, _ session: String) throws -> String {
        let link = try sure(OfficeSessions.of(office, session))
        let card = link.card.flatMap { office.findCard($0) }
        if let number = link.release, let release = office.findRelease(number) {
            let (done, all) = OfficeReleases.progress(office, number)
            let now = card.map { " Now: \(OfficeWords.cardLine(office, $0, session))." } ?? " No open card is free in it."
            return "This session works on \(OfficeWords.release(office, release)) now: \(done) of \(all) cards done.\(now)"
        }

        return "This session works on \(OfficeWords.cardLine(office, try sure(card), session)), a card without a release."
    }

    // ---- helpers ----

    /// "Environment home: Today holds 3 of its daily norm 5. Both environments: 6 of 9."
    private static func normLine(_ input: OfficeServerInput, _ office: OfficeData) -> String {
        let taken = OfficeDay.today(office).taken
        var line = "Environment \(input.environment): Today holds \(taken) of its daily norm \(office.dailyNorm)."
        let others = others(input)
        if !others.isEmpty {
            let load = OfficeDay.load(office, others.map(\.office))
            let all = environments(others.count + 1)
            line += " \(all.prefix(1).uppercased() + all.dropFirst()): \(load.bothTaken) of \(load.bothNorm)\(load.bothOver ? ", over the norm" : "")."
        } else if taken > office.dailyNorm {
            line += " That is over the norm."
        }

        return line
    }

    private static func others(_ input: OfficeServerInput) -> [DayPlanOffice] {
        input.others?() ?? []
    }

    /// A card a session takes comes into Today (D-588). The daily norm warns and never refuses
    /// (D-606): when Today already holds the norm, the answer says so, and the agent tells the owner.
    private static func overNorm(_ input: OfficeServerInput, _ office: OfficeData, _ card: OfficeCard) -> String? {
        OfficeSessions.comesIntoToday(office, card.number) && OfficeDay.load(office, others(input).map(\.office)).full
            ? "\(OfficeRefs.of(card)) came into a full Today. \(normLine(input, office)) Tell the owner in one line."
            : nil
    }

    /// "this environment", "both environments" or "all 3 environments".
    private static func environments(_ count: Int) -> String {
        switch count {
        case 1: return "this environment"
        case 2: return "both environments"
        default: return "all \(count) environments"
        }
    }

    private static func reason(_ reason: DayPlanReason) -> String {
        switch reason {
        case .week: return "planned for this week"
        case .releaseThisMonth: return "its release is promised this month"
        case .later: return "first in the queue of Later"
        }
    }

    /// The order of office_list: decks by code with the inbox last, then the row of the cards.
    private static func deckOrder(_ card: OfficeCard) -> (Int, String) {
        (card.deck == nil ? 1 : 0, card.deck ?? "")
    }

    private static func refs(_ args: OfficeArgs) -> [String] {
        let refs = args.list("refs")
        return refs.isEmpty ? args.list("ref") : refs
    }

    private static func findCard(_ input: OfficeServerInput, _ args: OfficeArgs) -> OfficeCard? {
        OfficeRefs.find(input.book.office, args.text("ref"))
    }

    private static func cardNotFound(_ input: OfficeServerInput, _ args: OfficeArgs) -> OfficeToolOutcome {
        fail(input, OfficeWords.refusal(.notFound, what: args.text("ref") ?? "no ref given"))
    }

    private static func noDeck(_ input: OfficeServerInput, _ deck: String) -> OfficeToolOutcome {
        fail(input, "No deck \(deck). Decks: \(deckCodes(input.book.office)).")
    }

    private static func noSession(_ input: OfficeServerInput) -> OfficeToolOutcome {
        fail(input, "This session has no Aiko session id: links work only in sessions of the Aiko terminal. Work on the card without a link.")
    }

    private static func deckCodes(_ office: OfficeData) -> String {
        office.decks.isEmpty ? "none yet" : office.decks.map(\.code).joined(separator: ", ")
    }

    /// A number in a sentence, or nothing, as C# puts a null into a string.
    private static func numberText(_ number: Int?) -> String {
        number.map(String.init) ?? ""
    }

    /// StringComparison.OrdinalIgnoreCase for a part of a text.
    private static func contains(_ text: String, _ part: String) -> Bool {
        text.range(of: part, options: [.caseInsensitive]) != nil
    }

    private static func parseWhen(_ text: String?) -> Horizon? {
        switch text?.trimmedText.lowercased() {
        case "today": return .today
        case "tomorrow": return .tomorrow
        case "week": return .week
        case "later": return .later
        case "done": return .done
        default: return nil
        }
    }

    private static func parseType(_ text: String?) -> CardType? {
        switch text?.trimmedText.lowercased() ?? "task" {
        case "task": return .task
        case "debt": return .debt
        case "idea": return .idea
        case "blocker": return .blocker
        default: return nil
        }
    }

    private static func parseRepeat(_ text: String?) -> CardRepeat? {
        switch text?.trimmedText.lowercased() ?? "none" {
        case "none": return CardRepeat.none
        case "daily": return .daily
        case "weekly": return .weekly
        default: return nil
        }
    }

    private static func appendWarnings(_ text: OfficeLines, _ warnings: [OfficeTextWarning], _ length: Int = 0) {
        for warning in warnings {
            text.append("\n" + OfficeWords.warning(warning, length))
        }
    }

    private static func say(_ input: OfficeServerInput, _ text: String) -> OfficeToolOutcome {
        OfficeToolOutcome(trimEnd(text), isError: false, book: input.book, changed: false)
    }

    private static func fail(_ input: OfficeServerInput, _ text: String) -> OfficeToolOutcome {
        OfficeToolOutcome(trimEnd(text), isError: true, book: input.book, changed: false)
    }

    private static func changed(_ input: OfficeServerInput, _ office: OfficeData, _ text: String) -> OfficeToolOutcome {
        OfficeToolOutcome(trimEnd(text), isError: false, book: input.book.with { $0.office = office }, changed: true)
    }

    private static func refused(_ input: OfficeServerInput, _ result: OfficeResult, _ what: String) throws -> OfficeToolOutcome {
        fail(input, OfficeWords.refusal(try sure(result.refusal), result.count, what: what))
    }

    /// A refusal about one card, named by its reference.
    private static func cardRefusal(_ result: OfficeResult, _ card: OfficeCard) throws -> String {
        OfficeWords.refusal(try sure(result.refusal), result.count, what: OfficeRefs.of(card))
    }

    private static func trimEnd(_ text: String) -> String {
        OfficeLines(text).trimmedEnd
    }
}
