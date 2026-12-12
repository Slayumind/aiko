import Foundation
import Testing

@testable import AikoKit

/// The rows of a column of the deck screen and the arithmetic of a card dragged over them (D-468,
/// D-477). Windows keeps this arithmetic in OfficeDeckView.Drag.cs and checks it with pictures; the
/// Mac keeps it in the core, so the cases are here.
struct OfficeBoardDragTests {
    /// Every row is 30 high and they stand one under the other from 0, the list from 0 to 600.
    static func column(_ when: Horizon, _ office: OfficeData, only: ClosedRange<Int>? = nil) -> BoardColumn {
        let rows = OfficeBoard.rows(office, "AIKO", when, OfficeBoardTests.today)
        var spans: [Int: BoardSpan] = [:]
        for at in rows.indices where only?.contains(at) ?? true {
            spans[at] = BoardSpan(top: Double(at * 30), height: 30)
        }
        return BoardColumn(when: when, rows: rows, spans: spans, listTop: 0, listBottom: 600)
    }

    static let later = column(.later, OfficeBoardTests.deck())

    /// Card 2, the first of release 1, held where it stands.
    static let drag = BoardDrag.of(later, index: 2)!

    @Test
    func laterStartsWithTheNewCardRowAndPutsEachGroupNameOverItsCards() {
        let rows = Self.later.rows

        #expect(rows.map(\.id) == ["add", "group:1", "card:2", "card:3", "group:2", "card:4", "group:none", "card:1"])
        #expect(rows[1].count == 2)
        #expect(rows[3].group == 1)
        #expect(OfficeBoard.rows(OfficeBoardTests.deck(), "AIKO", .today, OfficeBoardTests.today).isEmpty)
        #expect(OfficeBoard.rows(OfficeBoardTests.deck(), "GONE", .later, OfficeBoardTests.today).isEmpty)
    }

    @Test
    func aCardHeldWhereItStandsOverItsOwnColumnChangesNothing() {
        let aim = Self.drag.aim(Self.later, middle: 75)

        #expect(aim == BoardAim(to: .later, before: 3, gap: 3))
        #expect(!Self.drag.changes(aim, Self.later))
        // The row under it closes up and opens again: it stays where it was.
        #expect(Self.drag.shift(.later, 3, aim: aim) == 0)
        #expect(Self.drag.gapTop(Self.later, aim: aim) == 60)
    }

    @Test
    func aCardMovedPastTheMiddleOfTheNextCardLandsAtTheEndOfItsGroup() {
        let aim = Self.drag.aim(Self.later, middle: 80)

        #expect(aim == BoardAim(to: .later, before: nil, gap: 4))
        #expect(Self.drag.changes(aim, Self.later))
        #expect(Self.drag.shift(.later, 3, aim: aim) == -30)
        #expect(Self.drag.shift(.later, 4, aim: aim) == 0)
        #expect(Self.drag.gapTop(Self.later, aim: aim) == 90)
    }

    @Test
    func aCardStaysInItsGroupEvenWhenThePointerIsOverAnotherGroup() {
        // The middle is over "Soon card" of release 2; the card can only land in release 1.
        let aim = Self.drag.aim(Self.later, middle: 160)

        #expect(aim.before == nil)
        #expect(aim.gap == 4)
    }

    @Test
    func overAnotherColumnWithoutItsGroupThereIsNoGapButTheMoveCounts() {
        var office = OfficeBoardTests.deck()
        office = OfficeCards.add(office, "AIKO", "Today card", OfficeBoardTests.now, .owner, when: .today).office
        let today = Self.column(.today, office)

        let aim = Self.drag.aim(today, middle: 40)

        #expect(aim == BoardAim(to: .today, before: nil, gap: nil))
        #expect(Self.drag.gapTop(today, aim: aim) == nil)
        #expect(Self.drag.changes(aim, today))
        #expect(Self.drag.shift(.today, 1, aim: aim) == 0)
        // The rows of its own column close up behind it.
        #expect(Self.drag.shift(.later, 3, aim: aim) == -30)
    }

    @Test
    func overAnotherColumnWithItsGroupTheRowsThereSlideApart() {
        var office = OfficeBoardTests.deck()
        office = OfficeCards.add(office, "AIKO", "Today card", OfficeBoardTests.now, .owner, when: .today, release: 1).office
        let today = Self.column(.today, office)

        let aim = Self.drag.aim(today, middle: 20)

        #expect(aim == BoardAim(to: .today, before: 6, gap: 1))
        #expect(Self.drag.shift(.today, 1, aim: aim) == 30)
        #expect(Self.drag.gapTop(today, aim: aim) == 30)
    }

    @Test
    func nothingMovesWhileThePointerIsOverNoColumn() {
        #expect(Self.drag.shift(.later, 3, aim: nil) == 0)
        #expect(Self.drag.shift(.later, 7, aim: nil) == 0)
    }

    @Test
    func aListScrolledPastTheFirstCardsOfTheGroupPlacesBeforeTheFirstOneOnScreen() {
        // Only rows 3 and on are on screen: card 3 is the first of its group the list shows.
        let scrolled = Self.column(.later, OfficeBoardTests.deck(), only: 3...7)

        let aim = Self.drag.aim(scrolled, middle: -100)

        #expect(aim.before == 3)
    }

    @Test
    func aGapOutsideTheListHasNoPlaceOnScreen() {
        let short = BoardColumn(when: .later, rows: Self.later.rows, spans: Self.later.spans, listTop: 0, listBottom: 80)

        let aim = Self.drag.aim(short, middle: 80)

        #expect(Self.drag.gapTop(short, aim: aim) == nil)
    }

    @Test
    func onlyACardCanBeDragged() {
        #expect(BoardDrag.of(Self.later, index: 0) == nil)
        #expect(BoardDrag.of(Self.later, index: 1) == nil)
        #expect(BoardDrag.of(Self.later, index: 99) == nil)
    }
}
