import Foundation

/// The line shown when the mouse rests on the icon in the menu bar.
///
/// It used to say "Aiko" and nothing else, which wasted the one surface that always works. A
/// screen reader reads it too, and a face says nothing to one. The percent is the one on the button of
/// the environment, so it explains a tired face.
///
/// The twin of TrayText.cs on Windows, including the length: Windows keeps 128 characters with the
/// closing zero, macOS has no such limit, and one text for both is one text to read and translate.
public enum TrayText {
    public static let room = 127

    /// sessions: who waits for the person is said first, so a long line is never cut there. The icon says
    /// it with a number and a colour alone. Agents that work are no news.
    public static func tooltip(
        _ cards: [CardState], sessions: SessionCounts = .none, newerVersion: String? = nil, timeZone: TimeZone = .current
    ) -> String {
        var parts: [String] = []

        for card in cards {
            parts.append(card.fullest.map { "\(card.environment) \($0.percent)%" }
                ?? "\(card.environment): \(Strings.cardNoDataYet)")
        }

        if parts.isEmpty {
            parts.append("Aiko")
        }

        let waiting = waitingWords(sessions)
        if !waiting.isEmpty {
            parts.insert(waiting, at: 0)
        }

        if !cards.isEmpty && cards.allSatisfy({ $0.freshness == .none }) {
            parts.append(Strings.trayOpenClaudeCode)
        } else if cards.contains(where: { $0.freshness == .stale }) {
            let newest = cards.compactMap(\.updatedAt).max()
            parts.append(Strings.format(Strings.trayLastSeen, CardText.clock(newest, timeZone)))
        }

        if let newerVersion {
            parts.append(Strings.format(Strings.trayUpdateOut, newerVersion))
        }

        let text = parts.joined(separator: " · ")
        return text.count <= room ? text : String(text.prefix(room))
    }

    /// Who waits for the person, in words; empty when nobody does. The menu of the Dock icon says it too.
    public static func waitingWords(_ sessions: SessionCounts) -> String {
        BranchChips.row(SessionCounts(
            working: 0, waiting: sessions.waiting, done: sessions.done, stopped: sessions.stopped, firstWaiting: nil))
    }
}
