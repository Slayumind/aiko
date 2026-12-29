import Foundation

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

/// A face: the head, the same in every one, and what makes the mood on it, drawn in order.
public struct FacePicture: Sendable, Equatable {
    public let frame: FaceFrame
    public let head: FaceShape
    public let features: [FaceShape]
}

/// The face of Aiko: her porcelain mask as a chibi (D-669). The outlines are made by the design system
/// (FaceSet), and this puts them together. The core knows no drawing framework; the app turns the
/// shapes into a picture. A black line goes around the head and the signs, so one picture is seen on a
/// dark and on a light ground. The twin of FaceArt.cs.
public enum FaceArt {
    /// A state of the app: the mood of its face and the sign beside it.
    public static func draw(_ face: AikoFace, points: Double) -> FacePicture {
        let state = FaceSet.of(face)
        let bare = draw(state.mood, points: points)
        guard let sign = state.sign else { return bare }
        return FacePicture(frame: bare.frame, head: bare.head, features: bare.features + FaceSet.sign(sign))
    }

    /// A mood without a sign.
    public static func draw(_ mood: AikoMood, points: Double) -> FacePicture {
        let small = points <= FaceSet.smallUpTo
        return FacePicture(frame: FaceSet.frame(small), head: FaceSet.head(small), features: FaceSet.features(mood, small))
    }

    /// The face as the icon of the Dock, in the square of the icon of the app: the one takes the place of
    /// the other when the window opens, and nothing may jump.
    public static func icon(_ face: AikoFace, points: Double) -> FacePicture {
        let picture = draw(face, points: points)
        return FacePicture(frame: FaceSet.iconOfMac, head: picture.head, features: picture.features)
    }
}
