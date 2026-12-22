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
}
