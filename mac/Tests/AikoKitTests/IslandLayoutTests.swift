import Testing

@testable import AikoKit

struct IslandLayoutTests {
    /// "1" in Geist Mono 11, near enough: narrower than the least room a number gets.
    static let one = Extent(6.6, 13)

    /// Alone the face stands in a square, the same as the taskbar of Windows has: 34 along the top and
    /// bottom, and 38 along a side, where both lines of the island show.
    @Test(arguments: [(ScreenEdge.top, 34.0), (.bottom, 34), (.left, 38), (.right, 38)])
    func aloneTheFaceStandsInTheMiddleOfASquare(edge: ScreenEdge, side: Double) {
        let frame = IslandLayout.frame(edge: edge)

        #expect(frame.size == Extent(side, side))
        #expect(frame.face == Box((side - 18) / 2, (side - 18) / 2, 18, 18))
        #expect(frame.marks.isEmpty)
    }

    @Test
    func theDockedSideHasNoLine() {
        #expect(IslandLayout.frame(edge: .top).border == Edges(top: 0, right: 1, bottom: 1, left: 1))
    }

    /// The two corners at the screen are whole and the free ones are cut (D-448).
    @Test
    func theFreeCornersAreCut() {
        let box = Box(0, 0, 100, 40)

        #expect(IslandLayout.outline(box, IslandLayout.border(.top, docked: true), cut: 8) == [
            Point(0, 0), Point(100, 0), Point(100, 32), Point(92, 40), Point(8, 40), Point(0, 32),
        ])
        #expect(IslandLayout.outline(box, IslandLayout.border(.left, docked: true), cut: 8) == [
            Point(0, 0), Point(92, 0), Point(100, 8), Point(100, 32), Point(92, 40), Point(0, 40),
        ])
        #expect(IslandLayout.outline(box, IslandLayout.border(.top, docked: false), cut: 8).count == 8)
    }

    /// The side at the screen is open: the line of the slot shows at the free sides and their cuts.
    @Test
    func theSlotIsOpenAtTheScreen() {
        let size = Extent(100, 40)
        let (left, right) = (Box(0, 0, 8, 40), Box(92, 0, 8, 40))

        #expect(IslandLayout.slot(.top, size, cut: 8) == [left, right])
        #expect(IslandLayout.slot(.bottom, size, cut: 8) == [left, right])
        #expect(IslandLayout.slot(.left, size, cut: 8) == [right])
        #expect(IslandLayout.slot(.right, size, cut: 8) == [left])
    }

    /// The line that appears when the island is picked up comes out of the room around the face, so
    /// nothing on it moves.
    @Test(arguments: ScreenEdge.allCases)
    func nothingMovesByAPixelWhenTheLineAppears(edge: ScreenEdge) {
        let docked = IslandLayout.frame(edge: edge, sessions: [Self.one])
        let inHand = IslandLayout.frame(edge: edge, docked: false, sessions: [Self.one])

        #expect(inHand.border == Edges(top: 1, right: 1, bottom: 1, left: 1))
        #expect(docked.face == inHand.face)
        #expect(docked.marks == inHand.marks)
        #expect(docked.size == inHand.size)
    }

    // ---- the marks of the sessions (D-364) ----

    @Test
    func twoMarksComeTwelveAfterTheFaceAndTenApart() {
        let frame = IslandLayout.frame(edge: .top, sessions: [Self.one, Self.one])

        // 8 and the face, then 12, then two marks of 12 + 4 + 7 with 10 between them, and 12 at the end.
        #expect(frame.size == Extent(8 + 18 + 12 + 23 + 10 + 23 + 12, 34))
        #expect(frame.marks.count == 2)
        #expect(frame.marks[0].sign.x == frame.face.right + 12)
        #expect(frame.marks[1].sign.x - frame.marks[0].sign.x == 33)
        #expect(frame.marks[0].number.x == frame.marks[0].sign.x + 16)
    }

    @Test(arguments: ScreenEdge.allCases)
    func theMarksStandInTheRowOfTheFaceAtEveryEdge(edge: ScreenEdge) {
        let frame = IslandLayout.frame(edge: edge, sessions: [Self.one, Self.one])

        #expect(frame.marks.allSatisfy { $0.sign.centreY == frame.face.centreY })
        #expect(frame.face == IslandLayout.frame(edge: edge).face)
    }

    /// A stopped session comes before one that waits, so the first mark is not always "waits".
    @Test
    func aClickOnWaitsIsOnItsOwnMarkAndNotOnTheFirstOne() {
        let marks = [SessionMark(.stopped, 1), SessionMark(.asksYou, 1)]
        let frame = IslandLayout.frame(edge: .top, sessions: [Self.one, Self.one])
        let sign = frame.marks[1].sign

        #expect(IslandLayout.waitingPlace(frame, marks) == Box(sign.x - 4, sign.y - 4, 12 + 4 + 7 + 8, 20))
        #expect(IslandLayout.waitingPlace(frame, [SessionMark(.stopped, 1), SessionMark(.working, 1)]) == nil)
    }
}
