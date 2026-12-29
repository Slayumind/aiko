import Testing

@testable import AikoKit

/// The way from one face to another. The twin of TrayFaceMotionTests.cs.
struct TrayFaceMotionTests {
    private static let calm = FaceBlend.whole(.fresh)

    @Test
    func theWayStartsAtWhatIsThereAndEndsWhole() {
        let start = Self.calm.toward(.done)

        #expect(TrayFaceMotion.at(start, 0) == FaceBlend(.fresh, .done, 0))
        #expect(TrayFaceMotion.at(start, 1) == FaceBlend(.fresh, .done, 1))
        #expect(TrayFaceMotion.at(start, 1).isWhole)
    }

    @Test
    func theFaceComesWithoutASpring() {
        let shares = (0...100).map { TrayFaceMotion.at(Self.calm.toward(.done), Double($0) / 100).share }

        #expect(shares == shares.sorted())
        #expect(shares.last == 1)
    }

    @Test
    func aFaceThatIsThereAlreadyStaysAsItIs() {
        #expect(Self.calm.toward(.fresh) == Self.calm)
    }

    @Test
    func calledBackHalfwaySheTurnsAroundFromWhereSheIs() {
        #expect(FaceBlend(.fresh, .done, 0.25).toward(.fresh) == FaceBlend(.done, .fresh, 0.75))
    }

    @Test(arguments: [(0.2, AikoFace.fresh), (0.8, .done)])
    func aThirdFaceStartsFromTheOneThatIsSeenMore(share: Double, seen: AikoFace) {
        #expect(FaceBlend(.fresh, .done, share).toward(.error) == FaceBlend(seen, .error, 0))
    }

    /// The same face asked for again on the way to it goes on.
    @Test
    func theFaceOnItsWayAskedForAgainGoesOn() {
        let halfway = FaceBlend(.fresh, .done, 0.6)

        #expect(halfway.toward(.done) == halfway)
    }
}
