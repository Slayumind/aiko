import Foundation

/// A width and a height. It is not called Size so the drawing layer can still say CGSize.
public struct Extent: Sendable, Equatable {
    public let width: Double
    public let height: Double

    public init(_ width: Double, _ height: Double) {
        self.width = width
        self.height = height
    }

    public static let zero = Extent(0, 0)
}

/// A place in the same units as Box: points, with y growing downwards, the way both the mockup and
/// the Windows app count. The Mac window layer turns it over once, at the edge of the core.
public struct Point: Sendable, Equatable {
    public let x: Double
    public let y: Double

    public init(_ x: Double, _ y: Double) {
        self.x = x
        self.y = y
    }
}

/// Room on the four sides: the hairline, or the padding inside it.
public struct Edges: Sendable, Equatable {
    public let top: Double
    public let right: Double
    public let bottom: Double
    public let left: Double

    public init(top: Double, right: Double, bottom: Double, left: Double) {
        self.top = top
        self.right = right
        self.bottom = bottom
        self.left = left
    }

    public static let zero = Edges(top: 0, right: 0, bottom: 0, left: 0)

    /// Across is left plus right, along is top plus bottom.
    public var across: Double { left + right }
    public var along: Double { top + bottom }
}

/// One mark of the sessions after the face (D-364): its sign in a field of 12, and its number.
public struct IslandMarkSpot: Sendable, Equatable {
    public let sign: Box
    public let number: Box

    public init(sign: Box, number: Box) {
        self.sign = sign
        self.number = number
    }
}

/// Everything the island is, as numbers: how big it is, where its line is, and where the face and every
/// mark of a session sit inside it.
public struct IslandFrame: Sendable, Equatable {
    public let size: Extent
    public let border: Edges

    /// The square the face is drawn in.
    public let face: Box

    /// The marks of the sessions, in the order they were asked for.
    public let marks: [IslandMarkSpot]
}

/// The island, in numbers: the twin of IslandPanel.xaml.cs and of the sizes in Tokens.xaml.
///
/// The view draws what this says and nothing else, so the same island can be checked without a
/// screen. Every number here comes from the accepted mockup.
public enum IslandLayout {
    public static let faceSize = 18.0

    public static let line = 1.0

    /// The room around the face, the line included. Along a side of the screen both lines of the island
    /// show, and it looks lower than along the top at the same height, so it is a little taller there.
    public static func room(_ edge: ScreenEdge) -> Double { IslandPlacement.isHorizontal(edge) ? 8 : 10 }

    /// The room after the last mark of the sessions, the line included.
    public static let roomAfterMarks = 12.0

    /// The marks of the sessions: 12 after the face, a sign in a field of 12 and its number 4 after
    /// it, 10 between marks, in the same row. The numbers of IslandPanel.DrawSessions on Windows.
    public static let marksGap = 12.0
    public static let signSize = 12.0
    public static let numberGap = 4.0
    public static let numberLeast = 7.0
    public static let markGap = 10.0

    /// Docked, the side against the screen has no line: the island reads as part of
    /// the edge. In hand it is a whole thing of its own.
    public static func border(_ edge: ScreenEdge, docked: Bool) -> Edges {
        guard docked else {
            return Edges(top: line, right: line, bottom: line, left: line)
        }

        switch edge {
        case .top: return Edges(top: 0, right: line, bottom: line, left: line)
        case .bottom: return Edges(top: line, right: line, bottom: 0, left: line)
        case .left: return Edges(top: line, right: line, bottom: line, left: 0)
        case .right: return Edges(top: line, right: 0, bottom: line, left: line)
        }
    }

    /// The outline of the island in a box: a corner between two sides that have a line is cut at 45
    /// degrees (D-448), and the two corners at the edge of the screen stay whole. The twin of
    /// IslandShape.Outline.
    public static func outline(_ box: Box, _ line: Edges, cut: Double) -> [Point] {
        let (l, t, r, b) = (box.x, box.y, box.right, box.bottom)
        var points: [Point] = []
        func corner(_ free: Bool, _ first: Point, _ sharp: Point, _ second: Point) {
            points += free ? [first, second] : [sharp]
        }
        corner(line.left > 0 && line.top > 0, Point(l, t + cut), Point(l, t), Point(l + cut, t))
        corner(line.top > 0 && line.right > 0, Point(r - cut, t), Point(r, t), Point(r, t + cut))
        corner(line.right > 0 && line.bottom > 0, Point(r, b - cut), Point(r, b), Point(r - cut, b))
        corner(line.bottom > 0 && line.left > 0, Point(l + cut, b), Point(l, b), Point(l, b - cut))
        return points
    }

    /// The outline inside the line. Its cut is shorter, so the line is as thick along the cut as along
    /// a side.
    public static func inline(_ box: Box, _ line: Edges, cut: Double) -> [Point] {
        let inside = Box(box.x + line.left, box.y + line.top, max(0, box.width - line.across), max(0, box.height - line.along))
        let thickness = max(line.left, line.right, line.top, line.bottom)
        return outline(inside, line, cut: max(0, cut - (thickness * (2 - 2.0.squareRoot()))))
    }

    /// Where the line of the slot shows: its free sides and the cuts next to them. The slot is open at
    /// the screen edge, as the docked island has no line there. The twin of IslandShape.Open.
    public static func slot(_ edge: ScreenEdge, _ size: Extent, cut: Double) -> [Box] {
        let free = border(edge, docked: true)
        var strips: [Box] = []
        if free.left > 0 { strips.append(Box(0, 0, cut, size.height)) }
        if free.right > 0 { strips.append(Box(size.width - cut, 0, cut, size.height)) }
        return strips
    }

    /// The place that answers a click on the mark of "waits": the sign and its number, with 4 points
    /// to spare around them. Nil when nobody waits.
    public static func waitingPlace(_ frame: IslandFrame, _ marks: [SessionMark]) -> Box? {
        guard let index = marks.firstIndex(where: { $0.sign == .asksYou && $0.count > 0 }), index < frame.marks.count
        else { return nil }
        let spot = frame.marks[index]
        return Box(spot.sign.x - 4, spot.sign.y - 4, spot.number.right - spot.sign.x + 8, spot.sign.height + 8)
    }

    /// The island: the face, then the marks of the sessions in one row, the same at every edge. sessions:
    /// the size of the number of each mark, as the font measures it. Alone, the face stands in a square. The
    /// line is inside the room, so nothing moves by a pixel when the island lands and loses the line at the
    /// screen.
    public static func frame(edge: ScreenEdge, docked: Bool = true, sessions: [Extent] = []) -> IslandFrame {
        let room = room(edge)
        let face = Box(room, room, faceSize, faceSize)

        var marks: [IslandMarkSpot] = []
        var at = face.right + marksGap
        for number in sessions {
            let mark = IslandMarkSpot(
                sign: Box(at, face.centreY - (signSize / 2), signSize, signSize),
                number: Box(
                    at + signSize + numberGap, face.centreY - (number.height / 2), max(numberLeast, number.width), number.height))
            marks.append(mark)
            at = mark.number.right + markGap
        }

        return IslandFrame(
            size: Extent(marks.last.map { $0.number.right + roomAfterMarks } ?? (face.right + room), face.bottom + room),
            border: border(edge, docked: docked),
            face: face,
            marks: marks)
    }
}
