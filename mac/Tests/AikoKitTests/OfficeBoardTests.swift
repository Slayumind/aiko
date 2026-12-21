import Foundation
import Testing

@testable import AikoKit

/// The groups of the deck screen and a card let go in a column (D-477). The twin of
/// OfficeBoardTests in Aiko.Core.Tests.
struct OfficeBoardTests {
    static let now = OfficeMoment(2026, 11, 23, 10, 0, offsetMinutes: 60)

    static let today = DateOnly(2026, 11, 23)

    @Test
    func aColumnGroupsCardsByReleasesInRoadmapOrderThenWithoutARelease() {
        let office = OfficeReleases.plan(Self.deck(), 2, .thisMonth, Self.today, .owner).office

        let groups = OfficeBoard.groups(office, "AIKO", .later, Self.today)

        // Release 2 is this month, release 1 later: the roadmap puts 2 first.
        #expect(groups.map { $0.release?.number } == [2, 1, nil])
        #expect(groups[1].cards.map(\.title) == ["Later card", "Other later card"])
        #expect(groups[2].cards.map(\.title) == ["Loose card"])
    }

    @Test
    func doneEndsWithTheShippedReleasesFromTheNewest() {
        var office = Self.deck()
        office = OfficeReleases.add(office, "AIKO", "Old", "", [], .owner).office
        office = OfficeReleases.add(office, "AIKO", "New", "", [], .owner).office
        office = OfficeCards.add(office, "AIKO", "Old card", Self.now, .owner, when: .done, release: 3).office
        office = OfficeCards.add(office, "AIKO", "New card", Self.now, .owner, when: .done, release: 4).office
        office = OfficeCards.add(office, "AIKO", "Done loose card", Self.now, .owner, when: .done).office
        office = OfficeReleases.ship(office, 3, Self.now.adding(days: -10), .owner).office
        office = OfficeReleases.ship(office, 4, Self.now, .owner).office

        let groups = OfficeBoard.groups(office, "AIKO", .done, Self.today)

        #expect(groups.map { $0.release?.number } == [nil, 4, 3])
    }

    @Test
    func aGroupWithNoCardsInTheColumnIsNotShown() {
        #expect(OfficeBoard.groups(Self.deck(), "AIKO", .today, Self.today).isEmpty)
    }

    @Test
    func theOrderInsideAGroupFollowsThePlaceInTheColumn() {
        let office = OfficeCards.move(Self.deck(), 3, .later, Self.now, before: 2).office

        let group = OfficeBoard.groups(office, "AIKO", .later, Self.today).first { $0.release?.number == 1 }

        #expect(group?.cards.map(\.title) == ["Other later card", "Later card"])
    }

    @Test
    func aCardLetGoAtTheEndOfItsGroupLandsAfterItsGroupNotAtTheEndOfTheColumn() {
        // Later by order: 1 (none), 2 and 3 (release 1), 4 (release 2).
        let dropped = OfficeBoard.drop(Self.deck(), 2, .later, nil, Self.now)

        #expect(dropped.done)
        #expect(OfficeBoard.cards(dropped.office, "AIKO", .later).map(\.number) == [1, 3, 2, 4])
    }

    @Test
    func aCardLetGoAtTheEndOfTheLastGroupOfItsOwnColumnGoesToTheEnd() {
        var dropped = OfficeBoard.drop(Self.deck(), 4, .later, nil, Self.now).office
        dropped = OfficeBoard.drop(dropped, 1, .later, nil, Self.now).office

        #expect(OfficeBoard.cards(dropped, "AIKO", .later).map(\.number) == [2, 3, 4, 1])
    }

    @Test
    func aCardLetGoInAnotherColumnChangesItsHorizonAndKeepsTheChecklistRule() {
        let office = OfficeCards.edit(Self.deck(), 2, description: "- [ ] Open").office

        let refused = OfficeBoard.drop(office, 2, .done, nil, Self.now)
        let moved = OfficeBoard.drop(office, 3, .today, nil, Self.now)

        #expect(refused.refusal == .openChecklist)
        #expect(refused.count == 1)
        #expect(moved.office.findCard(3)?.when == .today)
    }

    @Test
    func aReleaseOfAnotherDeckPutsTheCardAmongTheCardsWithoutARelease() {
        var office = OfficeReleases.add(Self.deck(), "CC", "Crawler release", "", [], .owner).office
        office.cards = office.cards.map { card in card.number == 1 ? card.with { $0.release = 3 } : card }

        let groups = OfficeBoard.groups(office, "AIKO", .later, Self.today)

        #expect(OfficeBoard.groupOf(office, office.findCard(1)!) == nil)
        #expect(groups.contains { $0.release == nil && $0.cards.contains { $0.number == 1 } })
    }

    @Test
    func aCardIsBlockedOnlyByABlockerThatIsNotDone() {
        var office = OfficeCards.block(Self.deck(), 1, [2]).office

        #expect(OfficeBoard.isBlocked(office, 2))
        #expect(!OfficeBoard.isBlocked(office, 1))

        office = OfficeCards.done(office, 1, Self.now).office
        #expect(!OfficeBoard.isBlocked(office, 2))
    }

    /// Card 1 has no release, cards 2 and 3 are in release 1 (later), card 4 in release 2.
    /// The twin of DeckBarTests in Aiko.Core.Tests (AIKO-762).
    @Test
    func aColumnHasADivisionPerCardGroupedByRelease() {
        let board = OfficeBoard.board(Self.deck(), "AIKO", Self.today)!
        let later = board.columns.first { $0.when == .later }!

        #expect(later.bar.count == 4)
        #expect(later.bar.map(\.group) == later.groups.flatMap { group in group.cards.map { _ in group.release.map { String($0.number) } ?? "" } })
        #expect(later.bar.allSatisfy { $0.level == 0 })
    }

    @Test
    func aMonthHasADivisionPerRelease() {
        let months = DeckMonths.board(Self.deck(), "AIKO", Self.today)

        #expect(months.map(\.bar.count) == months.map(\.rows.count))
    }

    static func deck() -> OfficeData {
        var office = OfficeData()
        office.decks = [OfficeDeck(code: "AIKO", name: "Aiko"), OfficeDeck(code: "CC", name: "Code Crawler")]
        office = OfficeReleases.add(office, "AIKO", "Later", "", [], .owner).office
        office = OfficeReleases.add(office, "AIKO", "Soon", "", [], .owner).office
        office = OfficeCards.add(office, "AIKO", "Loose card", now, .owner).office
        office = OfficeCards.add(office, "AIKO", "Later card", now, .owner, release: 1).office
        office = OfficeCards.add(office, "AIKO", "Other later card", now, .owner, release: 1).office
        office = OfficeCards.add(office, "AIKO", "Soon card", now, .owner, release: 2).office
        return OfficeCards.add(office, "CC", "Card of another deck", now, .owner).office
    }
}
