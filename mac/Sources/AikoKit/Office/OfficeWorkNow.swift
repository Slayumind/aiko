import Foundation

/// What a linked session works on: a release with the card in work (nil before the first one), or
/// one card without a release (release is nil).
public struct WorkNow: Sendable, Equatable {
    public let release: OfficeRelease?
    public let card: OfficeCard?
}

/// The block "work now" of the start text (D-547): the release with its goal and open criteria, and
/// the card in work with its checklist and its last comment. It survives a compaction, so the agent
/// goes on without asking again. Ticked criteria are never shown.
public enum OfficeWorkNow {
    /// The last comment is cut to this many characters, the cut mark included.
    public static let commentMax = 1_500

    /// How much of the card is left out to fit: first the last comment, then the closed items.
    private enum Trim: CaseIterable {
        case whole
        case noComment
        case openItemsOnly
    }

    /// Nil when the session is not linked, or what it was linked to is gone.
    public static func of(_ office: OfficeData, _ session: String?) -> WorkNow? {
        guard let session, let link = OfficeSessions.of(office, session) else {
            return nil
        }

        if let number = link.release {
            guard let release = office.findRelease(number) else {
                return nil
            }

            return WorkNow(release: release, card: link.card.flatMap { office.findCard($0) }.flatMap { $0.status == .done ? nil : $0 })
        }

        guard let loose = link.card, let found = office.findCard(loose) else {
            return nil
        }

        return WorkNow(release: nil, card: found)
    }

    /// The block in at most room characters: whole, then without the last comment, then without
    /// the closed items. A block still too long is cut at the room, so the hook never goes over.
    public static func fit(_ office: OfficeData, _ work: WorkNow, _ room: Int) -> String? {
        var text = ""
        for trim in Trim.allCases {
            text = self.text(office, work, trim)
            if text.unitCount <= room {
                return text
            }
        }

        return room > 1 ? prefix(text, room - 1) + "…" : nil
    }

    public static func cut(_ body: String) -> String {
        body.unitCount <= commentMax ? body : prefix(body, commentMax - 1) + "…"
    }

    /// The first units of a text, one fewer when the last would be the first half of an emoji:
    /// half a character cannot go into JSON. The same units as Prefix on Windows.
    private static func prefix(_ text: String, _ units: Int) -> String {
        var head = Array(text.utf16.prefix(units))
        if let last = head.last, UTF16.isLeadSurrogate(last) {
            head.removeLast()
        }

        return String(decoding: head, as: UTF16.self)
    }

    private static func text(_ office: OfficeData, _ work: WorkNow, _ trim: Trim) -> String {
        let text = OfficeLines("Work now:\n")
        if let release = work.release {
            appendRelease(text, office, release)
            if work.card == nil {
                text.line("No card is in work yet.")
            }
        }

        if let card = work.card {
            text.line(work.release == nil
                ? "This session works on the card \(OfficeRefs.of(card)) · \(card.title)"
                : "Card in work: \(OfficeRefs.of(card)) · \(card.title)")
            appendCard(text, card, trim)
        }

        var result = text.text
        while result.hasSuffix("\n") {
            result.removeLast()
        }

        return result
    }

    private static func appendRelease(_ text: OfficeLines, _ office: OfficeData, _ release: OfficeRelease) {
        text.line("This session works on \(OfficeWords.release(office, release))")
        if !release.goal.isEmpty {
            text.line("Goal: " + release.goal)
        }

        if release.criteria.isEmpty {
            return
        }

        let open = release.criteria.filter { !$0.done }
        text.line(open.isEmpty ? "Open criteria: none, every criterion is ticked." : "Open criteria:")
        for criterion in open {
            text.line("  \(criterion.id). \(criterion.text)")
        }
    }

    private static func appendCard(_ text: OfficeLines, _ card: OfficeCard, _ trim: Trim) {
        let items = Checklist.items(card.description)
        let onlyOpen = trim == .openItemsOnly
        if !items.isEmpty {
            let done = items.filter(\.done).count
            text.line("Checklist (\(done) of \(items.count) done\(onlyOpen ? ", the done items are left out" : "")):")
            for item in items where !onlyOpen || !item.done {
                text.line("  \(item.index + 1). [\(item.done ? "x" : " ")] \(item.text)")
            }
        }

        if let last = card.comments.last, trim == .whole {
            text.line("Last comment, \(last.at.minuteText) \(last.author): \(cut(last.body))")
        }

        let leftOut = (trim != .whole && !card.comments.isEmpty) || (onlyOpen && items.contains { $0.done })
        if leftOut {
            text.line("office_show \(OfficeRefs.of(card)) gives the whole card.")
        }
    }
}
