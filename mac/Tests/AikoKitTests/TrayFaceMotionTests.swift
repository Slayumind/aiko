import Testing

@testable import AikoKit

struct TrayFaceMotionTests {
    @Test
    func theWayStartsAtWhatIsThereAndEndsWhole() {
        #expect(TrayFaceMotion.at(.rings, .wholeFace, 0) == .rings)
        #expect(TrayFaceMotion.at(.rings, .wholeFace, 1) == .wholeFace)
        #expect(TrayFaceMotion.at(IconFrame(0.4), .rings, 0) == IconFrame(0.4))
        #expect(TrayFaceMotion.at(IconFrame(0.4), .rings, 1) == .rings)
    }

    @Test
    func theFaceComesWithoutASpring() {
        let shares = (0...100).map { TrayFaceMotion.at(.rings, .wholeFace, Double($0) / 100).face }

        #expect(shares == shares.sorted())
        #expect(shares.last == 1)
    }

    @Test
    func noMomentOnTheWayIsEmpty() {
        for step in 0...8 {
            let frame = TrayFaceMotion.at(.wholeFace, .rings, Double(step) / 8)
            expectClose(1, frame.ringOpacity + frame.face, places: 6)
        }
    }
}
