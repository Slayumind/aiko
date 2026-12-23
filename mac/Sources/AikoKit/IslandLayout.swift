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

/// One environment on the island: the letter of its name, its ring, and the percentage; the letter and
/// the percentage slide out beside the ring when the island opens.
public struct IslandRingSpot: Sendable, Equatable {
    public let ring: Box

    /// What is on show of the percentage. Empty while the island is folded; the words are drawn at
    /// their full size and cut to this, so they slide into view instead of being squeezed.
    public let clip: Box

    /// Where the words themselves go, at full size, inside the clip.
    public let words: Box

    /// The same two for the letter of the environment, in front of the ring (D-421).
    public let letterClip: Box
    public let letter: Box

    public init(ring: Box, clip: Box, words: Box, letterClip: Box, letter: Box) {
        self.ring = ring
        self.clip = clip
        self.words = words
        self.letterClip = letterClip
        self.letter = letter
    }
}

/// One mark of the sessions after the rings (D-364): its sign in a field of 12, and its number.
public struct IslandMarkSpot: Sendable, Equatable {
    public let sign: Box
    public let number: Box

    public init(sign: Box, number: Box) {
        self.sign = sign
        self.number = number
    }
}

/// Everything the island is, as numbers: how big it is, where its line is, and where every ring, every percentage and the face sit inside it.
public struct IslandFrame: Sendable, Equatable {
    public let size: Extent
    public let border: Edges
    public let padding: Edges

    /// The room the rings live in, between the padding. It closes in on the face while a face is
    /// showing, so the face keeps the same room on every side (D-211).
    public let content: Box

    /// The size the rings and their percentages ask for. While the island closes in on the face
    /// this stays as it was, and the rings are drawn smaller instead.
    public let asked: Extent

    public let spots: [IslandRingSpot]

    /// The marks of the sessions, in the order they were asked for. They go with the percentages
    /// while the island closes in on the face; marksOpacity says how much of them is left.
    public let marks: [IslandMarkSpot]
    public let marksOpacity: Double

    /// The 18 point square the face is drawn in, in the middle of the content.
    public let face: Box
}

/// The island, in numbers: the twin of IslandPanel.xaml.cs and of the sizes in Tokens.xaml.
///
/// The view draws what this says and nothing else, so the same island can be checked without a
/// screen. Every number here comes from the accepted mockup.
public enum IslandLayout {
    public static let ringSize = 18.0

    /// Between two rings, along the edge.
    public static let ringGap = 8.0

    public static let line = 1.0

    /// The room inside the island, the line included: 24 across and 16 along, so two rings make a 68
    /// by 34 island. Along a side of the screen both lines of the island show, and it looks lower than
    /// along the top at the same height, so it is a little taller there.
    public static let roomAcross = 12.0
    public static func roomAlong(_ edge: ScreenEdge) -> Double { IslandPlacement.isHorizontal(edge) ? 8 : 10 }

    /// The marks of the sessions: 12 after the rings, a sign in a field of 12 and its number 4 after
    /// it, 10 between marks, in the same row. The numbers of IslandPanel.DrawSessions on Windows.
    public static let marksGap = 12.0
    public static let signSize = 12.0
    public static let numberGap = 4.0
    public static let numberLeast = 7.0
    public static let markGap = 10.0

    /// The gap between a ring and the letter before it or the percentage after it.
    public static let wordsGap = 6.0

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

    /// The missing line goes into the padding, so the rings do not move by a pixel when the island
    /// lands and the line on that side goes away.
    public static func padding(_ edge: ScreenEdge, docked: Bool) -> Edges {
        let line = border(edge, docked: docked)
        let along = roomAlong(edge)
        return Edges(
            top: along - line.top,
            right: roomAcross - line.right,
            bottom: along - line.bottom,
            left: roomAcross - line.left)
    }

    /// The room the face asks for: the island closes in on the side where its chrome is wider, so
    /// the face ends up with the same room on every side.
    public static func faceContent(_ edge: ScreenEdge) -> Extent {
        Extent(max(0, ringSize - max(0, (roomAcross - roomAlong(edge)) * 2)), ringSize)
    }

    /// How much of the words is painted at this share of the way open. They fade in over the last
    /// 60 % of the way, so a percentage that is only a sliver wide is not yet readable.
    public static func wordsOpacity(_ share: Double) -> Double {
        min(max((share - 0.4) / 0.6, 0), 1)
    }

    /// The island for these environments: one row at every edge, the same as along the top.
    ///
    /// - labels: the size of the percentage of each ring, as the font measures it. No labels at all
    ///   means the island nobody has set up yet: one thin ring and nothing else.
    /// - letters: the size of the letter of each environment, in the same order.
    /// - unfold: 0 folded, 1 with the letters and the percentages fully out.
    /// - faceFit: 0 rings, 1 closed in around the face.
    public static func frame(
        labels: [Extent],
        letters: [Extent] = [],
        edge: ScreenEdge,
        docked: Bool = true,
        unfold: Double = 0,
        faceFit: Double = 0,
        sessions: [Extent] = []
    ) -> IslandFrame {
        let share = min(max(unfold, 0), 1)
        let fit = min(max(faceFit, 0), 1)
        let line = border(edge, docked: docked)
        let pad = padding(edge, docked: docked)

        // With nothing set up there is one ring and no words at all.
        let words = labels.isEmpty ? [.zero] : labels.map(withGap)
        let names = words.indices.map { $0 < letters.count ? withGap(letters[$0]) : .zero }
        let widths = words.indices.map { ringSize + ((names[$0].width + words[$0].width) * share) }
        let tallest = (words + names).map { $0.height * share }.max() ?? 0
        let asked = Extent(widths.reduce(0, +) + (ringGap * Double(widths.count - 1)), max(ringSize, tallest))

        // The marks of the sessions after the rings. A face takes them away with the percentages.
        let marksWide = sessions.map { signSize + numberGap + max(numberLeast, $0.width) }
        let block = sessions.isEmpty ? 0 : marksGap + marksWide.reduce(0, +) + (markGap * Double(sessions.count - 1))
        let keep = 1 - fit
        let whole = Extent(
            asked.width + (block * keep), max(asked.height, (sessions.map { max(signSize, $0.height) }.max() ?? 0) * keep))

        let face = faceContent(edge)
        let content = Box(
            line.left + pad.left, line.top + pad.top,
            whole.width + ((face.width - whole.width) * fit),
            whole.height + ((face.height - whole.height) * fit))
        let size = Extent(content.width + pad.across + line.across, content.height + pad.along + line.along)

        // The rings keep the size they asked for and sit in the middle of the room, so closing in
        // on the face moves nothing sideways.
        let middle = content.centreY
        var at = content.centreX - (whole.width / 2)
        var spots: [IslandRingSpot] = []
        for index in words.indices {
            let name = names[index]
            let text = words[index]
            let letterClip = clip(at, middle, name, share)
            let ring = Box(letterClip.right, middle - (ringSize / 2), ringSize, ringSize)
            let textClip = clip(ring.right, middle, text, share)
            spots.append(IslandRingSpot(
                ring: ring,
                clip: textClip,
                words: Box(textClip.x + wordsGap, textClip.y, max(0, text.width - wordsGap), text.height),
                letterClip: letterClip,
                letter: Box(letterClip.x, letterClip.y, max(0, name.width - wordsGap), name.height)))
            at += widths[index] + ringGap
        }

        var marks: [IslandMarkSpot] = []
        at = content.centreX - (whole.width / 2) + asked.width + marksGap
        for (number, wide) in zip(sessions, marksWide) {
            marks.append(IslandMarkSpot(
                sign: Box(at, middle - (signSize / 2), signSize, signSize),
                number: Box(
                    at + signSize + numberGap, middle - (number.height / 2), max(numberLeast, number.width), number.height)))
            at += wide + markGap
        }

        return IslandFrame(
            size: size,
            border: line,
            padding: pad,
            content: content,
            asked: asked,
            spots: spots,
            marks: marks,
            marksOpacity: keep,
            face: Box(content.centreX - (ringSize / 2), middle - (ringSize / 2), ringSize, ringSize))
    }

    /// The words plus the gap that holds them off the ring.
    private static func withGap(_ words: Extent) -> Extent {
        words.width > 0 ? Extent(words.width + wordsGap, words.height) : .zero
    }

    /// As much of some words as is out, from this point on, in the middle of the row.
    private static func clip(_ x: Double, _ middle: Double, _ words: Extent, _ share: Double) -> Box {
        Box(x, middle - (words.height * share / 2), words.width * share, words.height * share)
    }
}
