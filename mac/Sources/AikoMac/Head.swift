import AppKit
import SwiftUI

/// The head of a screen (Keyline .kx-head), the twin of Theme/Head.cs on Windows: Oswald SemiBold
/// in capitals, the letters a little closer by headTracking. It is the only place of the window that
/// writes in capitals; the text itself stays in normal case in strings.json.
///
/// The lines are balanced, as text-wrap: balance does on the web: a head of two lines gets two
/// lines of near the same width, not one long line and one short word.
struct Head: View {
    let text: String
    /// The small head of a panel or a column: headSmall, whatever the width of the window.
    var small = false
    /// A name typed by a person, such as the title of a card, keeps its own case.
    var plain = false
    /// As high as its capitals and as wide as its letters, as text-box: trim-both cap alphabetic does:
    /// the room around the head is then the room the eye sees.
    var trimmed = false
    var color: Color = Theme.ink
    /// The width of the window: a head is headNarrow at 320 px, headSize from 1000 px.
    var windowWidth: CGFloat = 1000

    var body: some View {
        let size = Head.size(forWindow: windowWidth, small: small)
        HeadLines(
            lineHeight: size * CGFloat(Theme.headShare), space: Head.spaceWidth(size),
            over: trimmed ? Head.overCapitals(size) : 0, under: trimmed ? Head.belowBaseline(size) : 0,
            tail: trimmed ? size * CGFloat(Theme.headTracking) : 0
        ) {
            ForEach(Array(words.enumerated()), id: \.offset) { _, word in
                Text(word)
                    .font(Head.font(size))
                    .tracking(size * CGFloat(Theme.headTracking))
                    .foregroundStyle(color)
                    .fixedSize()
            }
        }
        .accessibilityElement(children: .ignore)
        .accessibilityLabel(text)
    }

    /// Split at plain spaces only: a no-break space keeps its words together.
    private var words: [String] {
        (plain ? text : text.uppercased()).split(separator: " ").map(String.init)
    }

    /// The size of the letters for a window of this width.
    static func size(forWindow width: CGFloat, small: Bool) -> CGFloat {
        if small {
            return Theme.headSmall
        }

        let share = min(max((width - 320) / (1000 - 320), 0), 1)
        return (Theme.headNarrow + (Theme.headSize - Theme.headNarrow) * share).rounded()
    }

    private static let faceName = "Oswald-SemiBold"

    /// Oswald, carried in Resources/Fonts and registered at startup (Theme.registerFonts). Without
    /// it the head is the system font, narrow and in the same weight.
    static func font(_ size: CGFloat) -> Font {
        NSFont(name: faceName, size: size) != nil
            ? .custom(faceName, size: size)
            : .system(size: size, weight: .semibold).width(.condensed)
    }

    /// From the baseline of the last line down to the bottom of the head, the twin of
    /// Head.BelowBaseline on Windows: a word beside the head stands on its baseline when lifted by
    /// this much less its own room under the baseline.
    static func belowBaseline(_ size: CGFloat) -> CGFloat {
        let face = NSFont(name: faceName, size: size) ?? .systemFont(ofSize: size, weight: .semibold)
        let line = size * CGFloat(Theme.headShare)
        let height = face.ascender - face.descender
        return line - ((line - height) / 2 + face.ascender)
    }

    /// From the top of the head down to its capitals.
    static func overCapitals(_ size: CGFloat) -> CGFloat {
        let face = NSFont(name: faceName, size: size) ?? .systemFont(ofSize: size, weight: .semibold)
        return size * CGFloat(Theme.headShare) - belowBaseline(size) - face.capHeight
    }

    /// The room of one space between two words of the head.
    static func spaceWidth(_ size: CGFloat) -> CGFloat {
        let face = NSFont(name: faceName, size: size) ?? .systemFont(ofSize: size, weight: .semibold)
        return (" " as NSString).size(withAttributes: [.font: face]).width + size * CGFloat(Theme.headTracking)
    }
}

/// The words of a head in balanced lines: the fewest lines that fit, then the narrowest width
/// that keeps that many lines. Each line is lineHeight high, its words in the middle of it.
private struct HeadLines: Layout {
    let lineHeight: CGFloat
    let space: CGFloat
    /// What a trimmed head leaves out: over the capitals of the first line, under the baseline of the
    /// last one, and the tracking after the last letter.
    let over: CGFloat
    let under: CGFloat
    let tail: CGFloat

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let lines = arrange(widths(subviews), limit: proposal.width ?? .infinity)
        guard let width = lines.map(\.width).max() else { return .zero }
        return CGSize(width: width - tail, height: CGFloat(lines.count) * lineHeight - over - under)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let sizes = subviews.map { $0.sizeThatFits(.unspecified) }
        let lines = arrange(sizes.map(\.width), limit: proposal.width ?? .infinity)
        for (row, line) in lines.enumerated() {
            var x = bounds.minX
            for index in line.items {
                let size = sizes[index]
                let y = bounds.minY - over + CGFloat(row) * lineHeight + (lineHeight - size.height) / 2
                subviews[index].place(at: CGPoint(x: x, y: y), proposal: .unspecified)
                x += size.width + space
            }
        }
    }

    private struct Line {
        var items: [Int] = []
        var width: CGFloat = 0
    }

    private func widths(_ subviews: Subviews) -> [CGFloat] {
        subviews.map { $0.sizeThatFits(.unspecified).width }
    }

    private func arrange(_ widths: [CGFloat], limit: CGFloat) -> [Line] {
        let lines = wrap(widths, limit)
        guard lines.count > 1, let widest = lines.map(\.width).max() else {
            return lines
        }

        var (low, high) = (widest / 2, widest)
        while high - low > 1 {
            let middle = (low + high) / 2
            if wrap(widths, middle).count > lines.count {
                low = middle
            } else {
                high = middle
            }
        }

        return wrap(widths, high)
    }

    private func wrap(_ widths: [CGFloat], _ limit: CGFloat) -> [Line] {
        var lines: [Line] = []
        var line = Line()
        for (index, width) in widths.enumerated() {
            let longer = line.items.isEmpty ? width : line.width + space + width
            if !line.items.isEmpty && longer > limit {
                lines.append(line)
                line = Line(items: [index], width: width)
            } else {
                line.items.append(index)
                line.width = longer
            }
        }

        if !line.items.isEmpty {
            lines.append(line)
        }

        return lines
    }
}
