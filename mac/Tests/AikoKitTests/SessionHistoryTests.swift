import Testing

@testable import AikoKit

/// D-611: the history of the links of sessions follows every write of an Office. The twin of
/// SessionHistoryTests in Aiko.Core.Tests.
struct SessionHistoryTests {
    private static let start = OfficeMoment(2026, 12, 11, 10, 0)

    private static func later(_ hours: Double) -> OfficeMoment {
        start.adding(ticks: Int64(hours * 3_600) * OfficeMoment.ticksPerSecond)
    }

    private static func office(_ release: Int?, card: Int? = nil, since: OfficeMoment = start, from: OfficeData = OfficeData()) -> OfficeData {
        var link = SessionLink(session: "s1", deck: "AIKO", since: since)
        link.release = release
        link.card = card
        return from.with { $0.sessions = [link] }
    }

    @Test
    func aLinkThatWasThereBeforeTheHistoryStartsWhenItWasMade() {
        let office = Self.office(44, since: Self.later(-3))
        let spans = SessionHistory.follow(office, office, Self.start).sessionHistory ?? []
        #expect(spans.count == 1)
        #expect(spans.first?.from == Self.later(-3))
        #expect(spans.first?.to == nil)
    }

    @Test
    func aLinkTakenAwayClosesItsSpanAndKeepsIt() {
        let linked = SessionHistory.follow(OfficeData(), Self.office(44), Self.start)
        let unlinked = SessionHistory.follow(linked, linked.with { $0.sessions = [] }, Self.later(2))
        #expect(unlinked.sessionHistory?.count == 1)
        #expect(unlinked.sessionHistory?.first?.to == Self.later(2))
        #expect(SessionHistory.of(unlinked, "s1", Self.later(1))?.release == 44)
        #expect(SessionHistory.of(unlinked, "s1", Self.later(3)) == nil)
    }

    @Test
    func aLinkThatMovesToACardStartsANewSpanNow() {
        let linked = SessionHistory.follow(OfficeData(), Self.office(44), Self.start)
        let moved = SessionHistory.follow(linked, Self.office(44, card: 600, from: linked), Self.later(1))
        #expect(moved.sessionHistory?.count == 2)
        #expect(SessionHistory.of(moved, "s1", Self.later(2))?.card == 600)
        #expect(SessionHistory.of(moved, "s1", Self.later(0.5))?.card == nil)
    }

    @Test
    func aWriteWithoutAChangeOfLinksChangesNoHistory() {
        let linked = SessionHistory.follow(OfficeData(), Self.office(44), Self.start)
        #expect(SessionHistory.follow(linked, linked, Self.later(5)).sessionHistory == linked.sessionHistory)
        #expect(SessionHistory.follow(OfficeData(), OfficeData(), Self.start).sessionHistory == nil)
    }
}
