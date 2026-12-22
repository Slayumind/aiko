import AikoKit
import AppKit
import SwiftUI

/// The state sign left of a name (D-552, D-571): in a row it stands in quiet brackets, «[~]», in the
/// column of marks, its character in the colour of its tone; in a count on the island and the chips
/// it stands alone. The word of the state is in its tip. The twin of SignMark.cs.
struct SignMark: View {
    /// The column of marks: as wide as three characters of the small mono type, «[x]».
    static let columnWidth: CGFloat = 22

    let sign: StateSign
    var size = Theme.textSmall

    /// Every part in this colour instead of its own: a row that asks to close is red whole.
    var tone: Color?

    /// Centred in the column of marks, or as wide as itself before a title.
    var inColumn = true

    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 0) {
            bracket("[")
            BareSign(sign: sign, size: size, tone: tone)
            bracket("]")
        }
        .frame(width: inColumn ? Self.columnWidth : nil)
        .tip(StateSigns.word(sign))
    }

    /// The brackets keep the quiet colour whatever the sign and the hover: only the sign speaks.
    private func bracket(_ text: String) -> some View {
        Text(text).font(Theme.mono(size)).foregroundStyle(tone ?? Theme.quietText)
    }

    /// The token of a tone of the signs.
    static func colour(_ tone: SignTone) -> Color {
        switch tone {
        case .quiet: return Theme.quietText
        case .positive: return Theme.positive
        case .caution: return Theme.caution
        case .critical: return Theme.destructive
        }
    }
}

/// The sign alone on a filled square, such as a colour that is chosen: in the tone of the ground under
/// it, its letter in the middle. A text would stand by its line and not by its letter. The twin of
/// SignMark.On; for the signs that are text and as high as a small letter.
struct SignOn: View {
    let sign: StateSign
    let tone: Color
    var size = Theme.textBody

    var body: some View {
        let face = Theme.monoFont(size, weight: .medium)
        Text(StateSigns.text(sign))
            .font(Theme.mono(size, weight: .medium))
            .foregroundStyle(tone)
            .offset(y: (face.xHeight - face.ascender - face.descender) / 2)
    }
}

/// The sign alone, as wide as itself. The characters of the font are not of one size: «*» and «~»
/// are small, «-» is a dot. So «* ~ / -» are drawn as lines with the stem of the type, all as high
/// as «?» and standing on the line of the text (D-562). The others stay text.
struct BareSign: View {
    let sign: StateSign
    var size = Theme.textSmall
    var tone: Color?

    /// The height of a capital of Geist Mono, its stem, and the width of a drawn sign by its height.
    private static let capShare: CGFloat = 0.72
    private static let stemShare: CGFloat = 0.083
    private static let widthShare: CGFloat = 0.66

    /// The box of a drawn sign and its line at a size of the type.
    static func box(_ size: CGFloat) -> CGSize {
        let height = (size * capShare).rounded()
        return CGSize(width: (height * widthShare).rounded(), height: height)
    }

    static func stem(_ size: CGFloat) -> CGFloat { size * stemShare }

    var body: some View {
        let text = StateSigns.text(sign)
        let colour = tone ?? SignMark.colour(StateSigns.tone(sign))
        if let outline = SignOutline(text) {
            let box = Self.box(size)
            let stem = Self.stem(size)
            outline
                .stroke(colour, style: StrokeStyle(lineWidth: stem, lineCap: .round, lineJoin: .round))
                .frame(width: box.width, height: box.height)
                .padding(.horizontal, stem / 2)
                .alignmentGuide(.firstTextBaseline) { $0.height }
        } else {
            Text(text).font(Theme.mono(size)).foregroundStyle(colour)
        }
    }
}

/// The lines of a drawn sign in a box as high as a capital.
struct SignOutline: Shape {
    private enum Kind { case star, wave, slash, dash }

    private let kind: Kind

    init?(_ text: String) {
        switch text {
        case "*": kind = .star
        case "~": kind = .wave
        case "/": kind = .slash
        case "-": kind = .dash
        default: return nil
        }
    }

    func path(in box: CGRect) -> Path {
        let (w, h, mid) = (box.width, box.height, box.height / 2)
        var path = Path()
        switch kind {
        case .star:
            let reach = h * 0.40
            for angle in [90.0, 30.0, 150.0] {
                let turn = CGFloat(angle * .pi / 180)
                let step = CGPoint(x: reach * cos(turn), y: reach * sin(turn))
                path.move(to: CGPoint(x: w / 2 - step.x, y: mid - step.y))
                path.addLine(to: CGPoint(x: w / 2 + step.x, y: mid + step.y))
            }
        case .wave:
            // One wave: up on the left, down on the right.
            let lift = h * 0.26
            path.move(to: CGPoint(x: 0, y: mid))
            path.addCurve(to: CGPoint(x: w / 2, y: mid), control1: CGPoint(x: w * 0.18, y: mid - lift), control2: CGPoint(x: w * 0.32, y: mid - lift))
            path.addCurve(to: CGPoint(x: w, y: mid), control1: CGPoint(x: w * 0.68, y: mid + lift), control2: CGPoint(x: w * 0.82, y: mid + lift))
        case .slash:
            path.move(to: CGPoint(x: w * 0.2, y: h - 0.5))
            path.addLine(to: CGPoint(x: w * 0.8, y: 0.5))
        case .dash:
            path.move(to: CGPoint(x: 0, y: mid))
            path.addLine(to: CGPoint(x: w, y: mid))
        }
        return path
    }
}

/// A sign drawn straight into an AppKit view whose y grows downwards: the island.
@MainActor
enum SignPaint {
    static func draw(_ sign: StateSign, in field: NSRect, alpha: CGFloat) {
        let size = Theme.textSmall
        let colour = NSColor(SignMark.colour(StateSigns.tone(sign))).withAlphaComponent(alpha)
        let text = StateSigns.text(sign)
        if let outline = SignOutline(text) {
            let box = BareSign.box(size)
            let place = CGRect(
                x: (field.midX - box.width / 2).rounded(), y: (field.midY - box.height / 2).rounded(), width: box.width, height: box.height)
            let path = NSBezierPath(cgPath: outline.path(in: CGRect(origin: .zero, size: place.size)).cgPath)
            path.transform(using: AffineTransform(translationByX: place.minX, byY: place.minY))
            path.lineWidth = BareSign.stem(size)
            path.lineCapStyle = .round
            path.lineJoinStyle = .round
            colour.setStroke()
            path.stroke()
        } else {
            let words = NSAttributedString(string: text, attributes: [.font: Theme.monoFont(size), .foregroundColor: colour])
            let measured = words.size()
            words.draw(at: NSPoint(x: field.midX - measured.width / 2, y: field.midY - measured.height / 2))
        }
    }
}

/// A sign with a number after it, for counts of sessions on the island and on the chips. The sign
/// stands in a square of the small icon size, so a number keeps its place for every sign.
struct CountedSign: View {
    let sign: StateSign
    let count: Int

    var body: some View {
        HStack(spacing: 4) {
            BareSign(sign: sign).frame(width: GlyphSize.small.rawValue, height: GlyphSize.small.rawValue)
            Text("\(count)")
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Theme.ink)
                .frame(minWidth: 7, alignment: .leading)
        }
        .fixedSize()
    }
}
