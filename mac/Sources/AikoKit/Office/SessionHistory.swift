import Foundation

/// The history of the links of sessions (D-611). Every write of an Office goes through follow, so a
/// link that is made, changed or taken away by the window or by an agent leaves its span; the
/// spend of an answer then finds the release of its own time (of). The twin of SessionHistory.cs.
public enum SessionHistory {
    /// Spans closed longer ago than this go: the spend journal reads no further back.
    public static let keptDays = 120

    /// The history after a change from before to after, at now.
    public static func follow(_ before: OfficeData, _ after: OfficeData, _ now: OfficeMoment) -> OfficeData {
        var history = after.sessionHistory ?? before.sessionHistory ?? []
        var closed: Set<String> = []
        for at in history.indices where history[at].to == nil {
            let span = history[at]
            if !after.sessions.contains(where: { same(span, $0) }) {
                history[at].to = now
                closed.insert(span.session)
            }
        }

        for link in after.sessions where !history.contains(where: { $0.to == nil && same($0, link) }) {
            // A link that moved on to another release or card starts now; a new link, or one made
            // before the history was kept, starts when it was made.
            history.append(SessionSpan(
                session: link.session, deck: link.deck, release: link.release, card: link.card,
                from: closed.contains(link.session) ? now : link.since))
        }

        let oldest = now.adding(days: -keptDays)
        history.removeAll { span in span.to.map { $0 < oldest } ?? false }
        return after.with { $0.sessionHistory = history.isEmpty ? nil : history }
    }

    /// The span of the session at the moment, or nil.
    public static func of(_ office: OfficeData, _ session: String, _ at: OfficeMoment) -> SessionSpan? {
        (office.sessionHistory ?? [])
            .filter { span in span.session == session && span.from <= at && (span.to.map { at < $0 } ?? true) }
            .stableSorted { $0.from > $1.from }
            .first
    }

    private static func same(_ span: SessionSpan, _ link: SessionLink) -> Bool {
        span.session == link.session && span.deck == link.deck && span.release == link.release && span.card == link.card
    }
}
