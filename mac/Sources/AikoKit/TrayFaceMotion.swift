import Foundation

/// Aiko at one moment: how much of the face she turns to is there, from 0 to 1. The head is the same in
/// both and stays whole, only the features and the signs change, so she never grows pale on the way.
public struct FaceBlend: Sendable, Equatable {
    public let from: AikoFace
    public let to: AikoFace
    public let share: Double

    public init(_ from: AikoFace, _ to: AikoFace, _ share: Double) {
        self.from = from
        self.to = to
        self.share = share
    }

    public static func whole(_ face: AikoFace) -> FaceBlend { FaceBlend(face, face, 1) }

    public var isWhole: Bool { share >= 1 }

    /// The start of the way to a face from what is there now. Called back halfway, she turns around from
    /// where she is; a third face starts from the one that is seen more.
    public func toward(_ next: AikoFace) -> FaceBlend {
        if next == to { return self }
        if next == from { return FaceBlend(to, from, 1 - share) }
        return FaceBlend(share < 0.5 ? from : to, next, 0)
    }
}

/// The way from one face to another (D-211, D-673): one fade over MotionScreen, for the menu bar icon,
/// the Dock icon and the island. The twin of TrayFaceMotion.cs, without the pictures Windows counts.
public enum TrayFaceMotion {
    /// The moment at t, from 0 to 1 of the time.
    public static func at(_ start: FaceBlend, _ t: Double) -> FaceBlend {
        FaceBlend(start.from, start.to, start.share + ((1 - start.share) * CubicBezier.standard.ease(t)))
    }
}
