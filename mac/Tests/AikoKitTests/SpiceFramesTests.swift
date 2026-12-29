import Testing

@testable import AikoKit

struct SpiceFramesTests {
    @Test(arguments: [(0.0, 0), (0.32, 0), (0.34, 1), (0.99, 2)])
    func aMoveGoesInWholeFrames(share: Double, frame: Int) {
        #expect(SpiceFrames.frame(share, of: 3) == frame)
    }

    @Test
    func afterTheLastFrameTheThingIsAtRest() {
        #expect(SpiceFrames.frame(1, of: 3) == nil)
        #expect(!SpiceFrames.isShifted(nil, of: 2))
    }

    @Test
    func aThingThatLandsIsShiftedInEveryFrameButTheLast() {
        #expect(SpiceFrames.isShifted(0, of: 2))
        #expect(!SpiceFrames.isShifted(1, of: 2))
    }

    @Test
    func aMassOpensFromNothingAndNeverClosesAgain() {
        #expect(SpiceFrames.cut.first == 0)
        #expect(SpiceFrames.cut == SpiceFrames.cut.sorted())
        #expect(SpiceFrames.cut.allSatisfy { $0 < 1 })
    }

    @Test
    func aHeadIsSetLetterByLetter() {
        #expect(SpiceFrames.typed("Office", 0) == "O")
        #expect(SpiceFrames.typed("Office", 0.5) == "Off")
        #expect(SpiceFrames.typed("Office", 1) == "Office")
        #expect(SpiceFrames.typed("", 0.5) == "")
    }
}
