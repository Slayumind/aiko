import Foundation

/// What the face sits on: the dark menu bar and Aiko's windows, or a light one.
public enum FaceGround: Sendable, Equatable, CaseIterable {
    case dark
    case light
}

/// One filled or stroked outline. Data is SVG path data, which SvgPath reads. A line has round ends
/// and round corners.
public struct FaceShape: Sendable, Equatable {
    public let data: String
    public let fill: String?
    public let stroke: String?
    public let width: Double

    public init(_ data: String, fill: String? = nil, stroke: String? = nil, width: Double = 0) {
        self.data = data
        self.fill = fill
        self.stroke = stroke
        self.width = width
    }
}

/// The square of the drawing that fills the picture.
public struct FaceFrame: Sendable, Equatable {
    public let left: Double
    public let top: Double
    public let size: Double
}

/// A face: its shapes, drawn in order.
public struct FacePicture: Sendable, Equatable {
    public let frame: FaceFrame
    public let shapes: [FaceShape]
}

/// The face of Aiko: her porcelain mask as a chibi (D-669). The outlines are made by the design system
/// (FaceSet), and this puts them together. The core knows no drawing framework; the app turns the
/// shapes into a picture. The twin of FaceArt.cs.
public enum FaceArt {
    /// A state of the app: the mood of its face and the sign beside it.
    public static func draw(_ face: AikoFace, _ ground: FaceGround, points: Double) -> FacePicture {
        let state = FaceSet.of(face)
        let bare = draw(state.mood, ground, points: points)
        guard let sign = state.sign else { return bare }
        return FacePicture(frame: bare.frame, shapes: bare.shapes + FaceSet.sign(sign, ground))
    }

    /// A mood without a sign.
    public static func draw(_ mood: AikoMood, _ ground: FaceGround, points: Double) -> FacePicture {
        let small = points <= FaceSet.smallUpTo
        return FacePicture(frame: FaceSet.frame(small), shapes: [FaceSet.head(ground, small)] + FaceSet.features(mood, small))
    }
}
