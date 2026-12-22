import Foundation

/// How the icon looks at one moment: how much of the face is there, from 0, only the rings, to 1,
/// only the face. The rings hold the rest, so the icon is never empty.
public struct IconFrame: Sendable, Equatable {
    public let face: Double

    public init(_ face: Double) {
        self.face = face
    }

    public static let rings = IconFrame(0)
    public static let wholeFace = IconFrame(1)

    public var ringOpacity: Double { 1 - face }

    public var showsFace: Bool { face > 0 }
}

/// The way between the rings and a face (D-211): one fade into the other over MotionScreen, for the
/// menu bar icon, the Dock icon and the island. It starts from what is there now, so a face called
/// back halfway does not jump.
public enum TrayFaceMotion {
    /// The frame at t, from 0 to 1 of the time.
    public static func at(_ from: IconFrame, _ to: IconFrame, _ t: Double) -> IconFrame {
        IconFrame(from.face + ((to.face - from.face) * CubicBezier.standard.ease(t)))
    }
}
