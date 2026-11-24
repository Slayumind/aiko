import Foundation
import Testing

@testable import AikoKit

/// The rows of a column of the deck screen and the arithmetic of a card dragged over them (D-468,
/// D-477). Windows keeps this arithmetic in OfficeDeckView.Drag.cs and checks it with pictures; the
/// Mac keeps it in the core, so the cases are here.
struct OfficeBoardDragTests {
    /// Every row is 30 high and they stand one under the other from 0, the list from 0 to 600.
    static func column(_ status: CardStatus, _ office: OfficeData, only: ClosedRange<Int>? = nil) -> BoardColumn {
        let rows = OfficeBoard.rows(office, "AIKO", status, OfficeBoardTests.today)
        var spans: [Int: BoardSpan] = [:]
        for at in rows.indices where only?.contains(at) ?? true {
            spans[at] = BoardSpan(top: Double(at * 30), height: 30)
        }
        return BoardColumn(status: status, rows: rows, spans: spans, listTop: 0, listBottom: 600)
    }

    static let backlog = column(.backlog, OfficeBoardTests.deck())

    /// Card 2, the first of release 1, held where it stands.
    static let drag = BoardDrag.of(backlog, index: 2)!

    @Test
    func theBacklogStartsWithTheNewCardRowAndPutsEachGroupNameOverItsCards() {
        let rows = Self.backlog.rows

        #expect(rows.map(\.id) == ["add", "group:1", "card:2", "card:3", "group:2", "card:4", "group:none", "card:1"])
        #expect(rows[1].count == 2)
        #expect(rows[3].group == 1)
        #expect(OfficeBoard.rows(OfficeBoardTests.deck(), "AIKO", .todo, OfficeBoardTests.today).isEmpty)
        #expect(OfficeBoard.rows(OfficeBoardTests.deck(), "GONE", .backlog, OfficeBoardTests.today).isEmpty)
    }

    @Test
    func aCardHeldWhereItStandsOverItsOwnColumnChangesNothing() {
        let aim = Self.drag.aim(Self.backlog, middle: 75)

        #expect(aim == BoardAim(to: .backlog, before: 3, gap: 3))
        #expect(!Self.drag.changes(aim, Self.backlog))
        // The row under it closes up and opens again: it stays where it was.
        #expect(Self.drag.shift(.backlog, 3, aim: aim) == 0)
        #expect(Self.drag.gapTop(Self.backlog, aim: aim) == 60)
    }

    @Test
    func aCardMovedPastTheMiddleOfTheNextCardLandsAtTheEndOfItsGroup() {
        let aim = Self.drag.aim(Self.backlog, middle: 80)

        #expect(aim == BoardAim(to: .backlog, before: nil, gap: 4))
        #expect(Self.drag.changes(aim, Self.backlog))
        #expect(Self.drag.shift(.backlog, 3, aim: aim) == -30)
        #expect(Self.drag.shift(.backlog, 4, aim: aim) == 0)
        #expect(Self.drag.gapTop(Self.backlog, aim: aim) == 90)
    }

    @Test
    func aCardStaysInItsGroupEvenWhenThePointerIsOverAnotherGroup() {
        // The middle is over "Soon card" of release 2; the card can only land in release 1.
        let aim = Self.drag.aim(Self.backlog, middle: 160)

        #expect(aim.before == nil)
        #expect(aim.gap == 4)
    }

    @Test
    func overAnotherColumnWithoutItsGroupThereIsNoGapButTheMoveCounts() {
        var office = OfficeBoardTests.deck()
        office = OfficeCards.add(office, "AIKO", "Todo card", OfficeBoardTests.now, .owner, status: .todo).office
        let todo = Self.column(.todo, office)

        let aim = Self.drag.aim(todo, middle: 40)

        #expect(aim == BoardAim(to: .todo, before: nil, gap: nil))
        #expect(Self.drag.gapTop(todo, aim: aim) == nil)
        #expect(Self.drag.changes(aim, todo))
        #expect(Self.drag.shift(.todo, 1, aim: aim) == 0)
        // The rows of its own column close up behind it.
        #expect(Self.drag.shift(.backlog, 3, aim: aim) == -30)
    }

    @Test
    func overAnotherColumnWithItsGroupTheRowsThereSlideApart() {
        var office = OfficeBoardTests.deck()
        office = OfficeCards.add(office, "AIKO", "Todo card", OfficeBoardTests.now, .owner, status: .todo, release: 1).office
        let todo = Self.column(.todo, office)

        let aim = Self.drag.aim(todo, middle: 20)

        #expect(aim == BoardAim(to: .todo, before: 6, gap: 1))
        #expect(Self.drag.shift(.todo, 1, aim: aim) == 30)
        #expect(Self.drag.gapTop(todo, aim: aim) == 30)
    }

    @Test
    func nothingMovesWhileThePointerIsOverNoColumn() {
        #expect(Self.drag.shift(.backlog, 3, aim: nil) == 0)
        #expect(Self.drag.shift(.backlog, 7, aim: nil) == 0)
    }

    @Test
    func aListScrolledPastTheFirstCardsOfTheGroupPlacesBeforeTheFirstOneOnScreen() {
        // Only rows 3 and on are on screen: card 3 is the first of its group the list shows.
        let scrolled = Self.column(.backlog, OfficeBoardTests.deck(), only: 3...7)

        let aim = Self.drag.aim(scrolled, middle: -100)

        #expect(aim.before == 3)
    }

    @Test
    func aGapOutsideTheListHasNoPlaceOnScreen() {
        let short = BoardColumn(status: .backlog, rows: Self.backlog.rows, spans: Self.backlog.spans, listTop: 0, listBottom: 80)

        let aim = Self.drag.aim(short, middle: 80)

        #expect(Self.drag.gapTop(short, aim: aim) == nil)
    }

    @Test
    func onlyACardCanBeDragged() {
        #expect(BoardDrag.of(Self.backlog, index: 0) == nil)
        #expect(BoardDrag.of(Self.backlog, index: 1) == nil)
        #expect(BoardDrag.of(Self.backlog, index: 99) == nil)
    }
}
