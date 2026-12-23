import Testing

@testable import AikoKit

struct IslandLayoutTests {
    /// "58%" in Geist Mono 11, near enough for a layout test.
    static let words = Extent(21, 13)

    static func two(_ edge: ScreenEdge, unfold: Double = 0, faceFit: Double = 0, docked: Bool = true) -> IslandFrame {
        IslandLayout.frame(
            labels: [words, words], edge: edge, docked: docked, unfold: unfold, faceFit: faceFit)
    }

    @Test
    func twoRingsOnATopEdgeMakeA68By34Island() {
        let frame = Self.two(.top)

        #expect(frame.size == Extent(68, 34))
    }

    /// Along a side both lines show, so the island is four points taller there.
    @Test
    func twoRingsOnASideEdgeStandInTheSameRow() {
        let frame = Self.two(.left)

        #expect(frame.size == Extent(68, 38))
        #expect(frame.spots[0].ring.y == frame.spots[1].ring.y)
    }

    @Test
    func theDockedSideHasNoLine() {
        #expect(Self.two(.top).border == Edges(top: 0, right: 1, bottom: 1, left: 1))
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

    @Test(arguments: ScreenEdge.allCases)
    func inHandTheLineGoesAllRound(edge: ScreenEdge) {
        let frame = Self.two(edge, docked: false)

        #expect(frame.border == Edges(top: 1, right: 1, bottom: 1, left: 1))
    }

    /// The line that appears when the island is picked up comes out of the padding, so the rings
    /// stay where they were.
    @Test(arguments: ScreenEdge.allCases)
    func theRingsDoNotMoveByAPixelWhenTheLineAppears(edge: ScreenEdge) {
        let docked = Self.two(edge)
        let inHand = Self.two(edge, docked: false)

        #expect(docked.spots.map(\.ring) == inHand.spots.map(\.ring))
        #expect(docked.size == inHand.size)
    }

    @Test(arguments: ScreenEdge.allCases)
    func theRingsStandInARowAtEveryEdge(edge: ScreenEdge) {
        let row = Self.two(edge).spots

        #expect(row[1].ring.x == row[0].ring.right + IslandLayout.ringGap)
        #expect(row[0].ring.y == row[1].ring.y)
    }

    @Test
    func openingThePercentagesWidensAHorizontalIslandAndLeavesItsHeight() {
        let folded = Self.two(.top)
        let open = Self.two(.top, unfold: 1)

        #expect(open.size.height == folded.size.height)
        #expect(open.size.width == folded.size.width + (2 * (Self.words.width + IslandLayout.wordsGap)))
    }

    /// Open, each ring says whose it is: the letter of its environment before it (D-421).
    @Test
    func theLetterOfTheEnvironmentSlidesOutBeforeItsRing() {
        let letter = Extent(7, 13)
        let folded = IslandLayout.frame(labels: [Self.words], letters: [letter], edge: .left)
        let open = IslandLayout.frame(labels: [Self.words], letters: [letter], edge: .left, unfold: 1)

        #expect(folded.spots[0].letterClip.width == 0)
        #expect(open.spots[0].letter.width == 7)
        #expect(open.spots[0].ring.x == open.spots[0].letter.right + IslandLayout.wordsGap)
        #expect(open.size.width == folded.size.width + 7 + Self.words.width + (2 * IslandLayout.wordsGap))
        #expect(open.size.height == folded.size.height)
    }

    @Test
    func halfwayOpenHalfOfThePercentageIsOnShow() {
        let half = Self.two(.top, unfold: 0.5).spots[0]

        #expect(half.clip.width == (Self.words.width + IslandLayout.wordsGap) / 2)
        #expect(half.clip.height == Self.words.height / 2)
    }

    /// The words keep their own size and slide out from under the cut, instead of being squashed.
    @Test
    func thePercentageIsCutOffRatherThanSqueezed() {
        let half = Self.two(.top, unfold: 0.5).spots[0]
        let open = Self.two(.top, unfold: 1).spots[0]

        #expect(half.words.width == open.words.width)
        #expect(half.words.height == open.words.height)
        #expect(half.words.x == half.clip.x + IslandLayout.wordsGap)
    }

    @Test
    func foldedThereIsNothingOfThePercentageToDraw() {
        let folded = Self.two(.top).spots[0]

        #expect(folded.clip.width == 0)
        #expect(folded.clip.height == 0)
    }

    @Test(arguments: [(0.0, 0.0), (0.4, 0.0), (0.7, 0.5), (1.0, 1.0)])
    func theWordsFadeInOverTheLastPartOfTheWay(share: Double, opacity: Double) {
        expectClose(opacity, IslandLayout.wordsOpacity(share), places: 6)
    }

    /// The island closes in on the face, and the face has the same room on every side (D-211).
    @Test(arguments: ScreenEdge.allCases)
    func withTheFaceTheIslandIsASquare(edge: ScreenEdge) {
        let frame = Self.two(edge, unfold: 1, faceFit: 1)
        let room = IslandLayout.roomAlong(edge)

        #expect(frame.size == Extent(18 + (2 * room), 18 + (2 * room)))
        #expect(frame.face.x == room)
        #expect(frame.face.y == room)
    }

    @Test
    func onTheWayToTheFaceTheIslandIsBetweenTheTwo() {
        let rings = Self.two(.top)
        let half = Self.two(.top, faceFit: 0.5)
        let face = Self.two(.top, faceFit: 1)

        #expect(half.size.width < rings.size.width)
        #expect(half.size.width > face.size.width)
    }

    /// The rings keep the size they asked for while the island closes in: they fade where they are.
    @Test
    func theRingsStayInTheMiddleWhileTheIslandClosesIn() {
        let rings = Self.two(.top)
        let face = Self.two(.top, faceFit: 1)

        #expect(face.asked == rings.asked)
        expectClose(rings.spots[0].ring.centreX - rings.content.centreX,
                    face.spots[0].ring.centreX - face.content.centreX, places: 6)
    }

    @Test
    func withNothingSetUpThereIsOneRingAndNoPercentage() {
        let frame = IslandLayout.frame(labels: [], edge: .top, unfold: 1)

        #expect(frame.spots.count == 1)
        #expect(frame.spots[0].clip.width == 0)
        #expect(frame.size == Extent(42, 34))
    }

    // ---- the marks of the sessions (D-364) ----

    /// "1" in Geist Mono 11, near enough: narrower than the least room a number gets.
    static let one = Extent(6.6, 13)

    @Test
    func twoMarksOnATopEdgeComeTwelveAfterTheRingsAndTenApart() {
        let frame = IslandLayout.frame(labels: [Self.words, Self.words], edge: .top, sessions: [Self.one, Self.one])

        // 68 for the rings, then 12, then two marks of 12 + 4 + 7 with 10 between them.
        #expect(frame.size == Extent(68 + 12 + 23 + 10 + 23, 34))
        #expect(frame.marks.count == 2)
        #expect(frame.marks[1].sign.x - frame.marks[0].sign.x == 33)
        #expect(frame.marks[0].number.x == frame.marks[0].sign.x + 16)
        #expect(frame.marksOpacity == 1)
    }

    /// A stopped session comes before one that waits, so the first mark is not always "waits".
    @Test
    func aClickOnWaitsIsOnItsOwnMarkAndNotOnTheFirstOne() {
        let marks = [SessionMark(.stopped, 1), SessionMark(.asksYou, 1)]
        let frame = IslandLayout.frame(labels: [Self.words], edge: .top, sessions: [Self.one, Self.one])
        let sign = frame.marks[1].sign

        #expect(IslandLayout.waitingPlace(frame, marks) == Box(sign.x - 4, sign.y - 4, 12 + 4 + 7 + 8, 20))
        #expect(IslandLayout.waitingPlace(frame, [SessionMark(.stopped, 1), SessionMark(.working, 1)]) == nil)
    }

    /// An environment with no numbers keeps its place empty: a letter and a ring, no room for words.
    @Test
    func anEnvironmentWithNoNumbersTakesNoRoomForThem() {
        let frame = IslandLayout.frame(labels: [Extent(0, 13), Self.words], edge: .top, unfold: 1)

        #expect(frame.spots[0].clip.width == 0)
        #expect(frame.spots[1].ring.x == frame.spots[0].ring.right + IslandLayout.ringGap)
    }

    @Test
    func onASideEdgeTheMarksStandInTheSameRow() {
        let frame = IslandLayout.frame(labels: [Self.words], edge: .left, sessions: [Self.one, Self.one])

        #expect(frame.marks[1].sign.x - frame.marks[0].sign.x == 33)
        #expect(frame.marks[0].sign.centreY == frame.spots[0].ring.centreY)
    }

    @Test
    func theRingsMakeRoomForTheMarksAndDoNotOverlapThem() {
        let frame = IslandLayout.frame(labels: [Self.words, Self.words], edge: .top, sessions: [Self.one])

        #expect(frame.marks[0].sign.x >= frame.spots[1].ring.right + 12)
    }

    @Test
    func aFaceTakesTheMarksAwayWithThePercentages() {
        let plain = IslandLayout.frame(labels: [Self.words, Self.words], edge: .top, faceFit: 1)
        let marked = IslandLayout.frame(labels: [Self.words, Self.words], edge: .top, faceFit: 1, sessions: [Self.one])

        #expect(marked.size == plain.size)
        #expect(marked.marksOpacity == 0)
    }
}
