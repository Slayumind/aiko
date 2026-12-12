import Foundation

/// The plain English the Office tools answer with. The model reads it, so each line is short and
/// a refusal says why and what to do next. Lines end with "\n" on both systems, so the same reply
/// reads the same on Windows and on the Mac.
public enum OfficeWords {
    /// The words of the row (D-588), the same for the agent as for the window.
    public static func when(_ when: Horizon) -> String {
        switch when {
        case .today: return "Today"
        case .tomorrow: return "Tomorrow"
        case .week: return "This week"
        case .later: return "Later"
        case .done: return "Done"
        }
    }

    public static func column(_ column: RoadmapColumn) -> String {
        switch column {
        case .thisMonth: return "This month"
        case .nextMonth: return "Next month"
        case .later: return "Later"
        }
    }

    public static func type(_ type: CardType) -> String {
        type.rawValue.lowercased()
    }

    /// "release #3 Cards & Decks", or "goal #3 …" in an area.
    public static func release(_ office: OfficeData, _ release: OfficeRelease) -> String {
        "\(isArea(office, release) ? "goal" : "release") #\(release.number) \(release.name)"
    }

    /// One short line: reference, title, when, release, and a mark for blockers.
    public static func cardLine(_ office: OfficeData, _ card: OfficeCard, _ session: String? = nil) -> String {
        var line = "\(OfficeRefs.of(card)) · \(card.title) · \(when(card.when))"
        if let number = card.release, let found = office.findRelease(number) {
            line += " · " + release(office, found)
        }

        if !OfficeCards.blockersOf(office, card.number).isEmpty {
            line += " · blocked"
        }

        if let holder = OfficeSessions.holderOf(office, card.number) {
            line += holder.session == session ? " · now in this session" : " · now in another session"
        }

        return line
    }

    /// The whole card: what it is, where it stands, its text, its checklist with numbers, the
    /// blockers and the comments.
    public static func cardDetails(_ office: OfficeData, _ card: OfficeCard, _ session: String?) -> String {
        let text = OfficeLines()
        text.line("\(OfficeRefs.of(card)) · \(card.title)")
        text.line("Deck: \(card.deck ?? "inbox") · type: \(type(card.type)) · when: \(when(card.when))")
        if let number = card.release, let found = office.findRelease(number) {
            text.line("In \(release(office, found))")
            if let wave = found.waves.first(where: { $0.id == card.wave }) {
                text.line("In wave \(wave.id) · \(wave.name) · \(wave.live ? "live" : "in progress")")
            }
        }

        if card.repeats != .none {
            text.line("Repeats: \(card.repeats.rawValue.lowercased())")
        }

        if let changed = card.changed {
            text.line("Changed: " + changed)
        }

        if let holder = OfficeSessions.holderOf(office, card.number) {
            text.line(holder.session == session
                ? "Now in this session."
                : "Now in session \(holder.session): another session works on it, do not take it.")
        }

        let prose = Checklist.prose(card.description)
        if !prose.isEmpty {
            text.line().line(prose)
        }

        let items = Checklist.items(card.description)
        if !items.isEmpty {
            text.line().line("Checklist (\(items.filter(\.done).count) of \(items.count) done):")
            appendChecklist(text, card)
        }

        let blockers = OfficeCards.blockersOf(office, card.number)
        if !blockers.isEmpty {
            text.line().line("Blocked by:")
            for blocker in blockers {
                text.line("  " + cardLine(office, blocker, session))
            }
        }

        if !card.blocks.isEmpty {
            text.line().line("Blocks: " + blockedRefs(office, card))
        }

        if !card.comments.isEmpty {
            text.line().line("Comments:")
            for comment in card.comments {
                let body = comment.body.replacingOccurrences(of: "\n", with: "\n    ")
                text.line("  \(comment.at.minuteText) \(comment.author): \(body)")
            }
        }

        return text.trimmedEnd
    }

    public static func checklistText(_ card: OfficeCard) -> String {
        let items = Checklist.items(card.description)
        if items.isEmpty {
            return "\(OfficeRefs.of(card)) has no checklist."
        }

        let text = OfficeLines()
        text.line("\(OfficeRefs.of(card)) checklist (\(items.filter(\.done).count) of \(items.count) done):")
        appendChecklist(text, card)
        return text.trimmedEnd
    }

    public static func releaseDetails(
        _ office: OfficeData, _ release: OfficeRelease, _ today: DateOnly, _ session: String?
    ) -> String {
        let (done, all) = OfficeReleases.progress(office, release.number)
        let text = OfficeLines()
        text.line("\(self.release(office, release)) · deck \(release.deck)")
        if let shippedAt = release.shippedAt {
            text.line("\(isArea(office, release) ? "Reached" : "Shipped") \(shippedAt.day.text).")
        } else {
            let month = release.month.map { " (\($0))" } ?? ""
            let overdue = OfficeReleases.isOverdue(release, today) ? ", overdue: the owner decides where it goes" : ""
            text.line("Roadmap: \(column(OfficeReleases.columnOf(release, today)))\(month)\(overdue).")
        }

        text.line("Cards: \(done) of \(all) done.")
        if !release.goal.isEmpty {
            text.line().line("Goal: " + release.goal)
        }

        if !release.criteria.isEmpty {
            text.line().line("Criteria (\(release.criteria.filter(\.done).count) of \(release.criteria.count) ticked):")
            for criterion in release.criteria {
                text.line("  \(criterion.id). \(mark(criterion.done)) \(criterion.text)")
                if let now = criterion.now {
                    text.line("     now: " + now)
                }
            }
        }

        // The cards by waves (D-592): each wave with its id and state, then the cards without one.
        let groups = OfficeWaves.groups(office, release.number)
        if release.waves.isEmpty && !groups.isEmpty {
            text.line().line("Cards:")
        }

        for group in groups {
            if !release.waves.isEmpty {
                text.line().line(group.wave.map { wave in
                    "Wave \(wave.id) · \(wave.name) · \(wave.liveAt.map { "live since " + $0.day.text } ?? "in progress"):"
                } ?? "Without a wave:")
            }

            if group.cards.isEmpty {
                text.line("  (no cards)")
            }

            for card in group.cards.inRow() {
                text.line("  " + cardLine(office, card, session))
            }
        }

        return text.trimmedEnd
    }

    public static func warning(_ warning: OfficeTextWarning, _ length: Int = 0) -> String {
        switch warning {
        case .longTitle:
            return "Note: the title has \(length) characters. Keep it within \(OfficeText.titleMax), so it fits one line of a list."
        case .noChecklist:
            return "Note: the card has no checklist. Add one line per result that can be checked with yes or no, unless the card is one small result."
        case .longDescription:
            return "Note: the description is longer than one or two sentences. Keep it short and move the details to the checklist or a comment."
        case .criteriaCount:
            return "Note: the release has \(length) criteria. Keep \(OfficeText.criteriaMin) to \(OfficeText.criteriaMax): each one a result of the goal that can be checked with yes or no."
        case .vagueCriterion:
            return "Note: a criterion uses a word that cannot be checked (works, better, fast, easy) and no number. Say what a person can do or see, or give a number and how it is measured."
        case .calendarCriterion:
            return "Note: a criterion waits for time to pass. A criterion is a check that can be done now."
        case .longComment:
            return "Note: the comment is long. Keep a few lines (up to \(OfficeText.maxCommentLines)): what changed and what is left."
        }
    }

    /// Why a change was refused and what to do instead.
    public static func refusal(_ refusal: OfficeRefusal, _ count: Int = 0, what: String? = nil) -> String {
        switch refusal {
        case .notFound:
            return "Not found\(what.map { ": " + $0 } ?? ""). Check the reference with office_list or office_show."
        case .ownerOnly:
            return "Refused: only the owner decides this. Ask him. If he asked for exactly this change in so many words, call again with ownerAsked: true."
        case .openChecklist:
            return "Refused: \(what ?? "the card") has \(count) open checklist item\(count == 1 ? "" : "s"). Tick each one or remove it with office_check, then mark the card done."
        case .openCriteria:
            return "Refused: \(what ?? "the release") has \(count) criteri\(count == 1 ? "on" : "a") without a tick. It ships only with every criterion ticked."
        case .emptyTitle:
            return "Refused: the text is empty."
        case .otherDeck:
            return "Refused: the card is not in the release of this session."
        case .heldCriterion:
            return "Refused: \(count) open blocker\(count == 1 ? " holds" : "s hold") this criterion. Close the blocker first, or take it off the criterion with office_set_release."
        case .shipped:
            return "Refused: this release is shipped or this goal reached. It takes no changes."
        case .blockLoop:
            return "Refused: a blocker that blocks other cards keeps its type."
        case .edge:
            return "Refused: the card is at the end of the row, or done. Mark it done with office_move when: done, or move a done card back by its name."
        case .takenBySession:
            return "Refused: another session works on \(what ?? "this card") now. Take another card."
        case .badCode:
            return "Refused: a deck code is 2 to 6 Latin letters or digits, a letter first."
        case .codeTaken:
            return "Refused: this deck code is taken."
        case .busy:
            return "Aiko could not read or write the Office files just now. Nothing was changed. Try again."
        case .notRepeating:
            return "Refused: the card does not repeat."
        }
    }

    private static func isArea(_ office: OfficeData, _ release: OfficeRelease) -> Bool {
        office.findDeck(release.deck)?.kind == .area
    }

    /// "AIKO-5 blocks AIKO-6, AIKO-7 now.", or that it blocks nothing.
    public static func blocksText(_ office: OfficeData, _ blocker: OfficeCard) -> String {
        if blocker.blocks.isEmpty {
            return "\(OfficeRefs.of(blocker)) blocks no card now."
        }

        return "\(OfficeRefs.of(blocker)) blocks \(blockedRefs(office, blocker)) now."
    }

    /// The refs of the cards a blocker holds: "AIKO-12, #40" for a card that is gone.
    private static func blockedRefs(_ office: OfficeData, _ blocker: OfficeCard) -> String {
        blocker.blocks.map { number in office.findCard(number).map(OfficeRefs.of) ?? "#\(number)" }.joined(separator: ", ")
    }

    /// "a task", "an idea": the article a type word takes in English.
    private static func withArticle(_ word: String) -> String {
        ("aeiou".contains(word.first ?? "x") ? "an " : "a ") + word
    }

    /// The answer to a block or an unblock. A block makes the card a blocker, and an unblock leaves
    /// it one, so the agent is told when the type changed and that it stays.
    public static func blockChangeText(_ office: OfficeData, _ before: OfficeCard, _ after: OfficeCard) -> String {
        let text = blocksText(office, after)
        if before.type != .blocker && after.type == .blocker {
            return "\(OfficeRefs.of(after)) was \(withArticle(type(before.type))) and is a blocker now. \(text)"
        }

        if after.type == .blocker && after.blocks.isEmpty {
            return text + " It stays a blocker: office_edit changes its type."
        }

        return text
    }

    /// The checklist as the agent reads it. Only open: the done items are left out.
    static func appendChecklist(_ text: OfficeLines, _ card: OfficeCard, onlyOpen: Bool = false) {
        for item in Checklist.items(card.description) where !onlyOpen || !item.done {
            text.line("  \(item.index + 1). \(mark(item.done)) \(item.text)")
        }
    }

    /// The sign of a line that is done or open, as the window shows it.
    private static func mark(_ done: Bool) -> String {
        StateSigns.inRow(StateSigns.ofWork(done: done, blocked: false))
    }
}

/// A text built line by line, like a StringBuilder. Every line ends with "\n" on every system, as
/// OfficeLines does on Windows, where AppendLine would write "\r\n".
final class OfficeLines {
    private(set) var text = ""

    init(_ start: String = "") {
        text = start
    }

    @discardableResult
    func line(_ line: String = "") -> OfficeLines {
        text += line + "\n"
        return self
    }

    @discardableResult
    func append(_ part: String) -> OfficeLines {
        text += part
        return self
    }

    /// TrimEnd: the white space at the end goes.
    var trimmedEnd: String {
        var result = text
        while let last = result.unicodeScalars.last, last.properties.isWhitespace {
            result.unicodeScalars.removeLast()
        }
        return result
    }
}
