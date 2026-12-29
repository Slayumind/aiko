import SwiftUI

/// The top of a stage (Keyline, the mockup .top.wraps): the name, its quiet words and the choices, on
/// one line while they fit. A name that a person wrote can be any length: beside a name set as .cut
/// the quiet words (.grow) leave first, whole, because a count cut in the middle is another count. Then
/// the name is cut, down to cutFloor, and only then a part goes to a new line. The words, or the name
/// when they are gone, take what is left of their line, so the choices stand at the right edge. Parts
/// stand Space14 apart, lines Space4, and the parts of a line stand on one baseline. The twin of
/// StageTop.cs.
struct StageTop: Layout {
    enum Part {
        case plain, cut, grow
    }

    struct PartKey: LayoutValueKey {
        static let defaultValue = Part.plain
    }

    /// The least width of the cut part: an icon and the first letters of a name.
    static let cutFloor: CGFloat = 96

    /// Widths that add up to the line exactly may miss it by the fractions of a double.
    private static let slack: CGFloat = 0.01

    private struct Line {
        var parts: [(index: Int, width: CGFloat)] = []

        var taken: CGFloat {
            parts.reduce(0) { $0 + $1.width } + Theme.space14 * CGFloat(max(0, parts.count - 1))
        }
    }

    func sizeThatFits(proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) -> CGSize {
        let lines = lines(subviews, room: proposal.width ?? .infinity)
        let height = lines.reduce(0) { $0 + tall($1, subviews) } + Theme.space4 * CGFloat(max(0, lines.count - 1))
        return CGSize(width: lines.map(\.taken).max() ?? 0, height: height)
    }

    func placeSubviews(in bounds: CGRect, proposal: ProposedViewSize, subviews: Subviews, cache: inout ()) {
        let lines = lines(subviews, room: bounds.width)
        var top = bounds.minY
        for line in lines {
            let baseline = line.parts.map { size($0, subviews)[.lastTextBaseline] }.max() ?? 0
            var x = bounds.minX
            for part in line.parts {
                let y = top + baseline - size(part, subviews)[.lastTextBaseline]
                subviews[part.index].place(at: CGPoint(x: x, y: y), proposal: ProposedViewSize(width: part.width, height: nil))
                x += part.width + Theme.space14
            }
            top += tall(line, subviews) + Theme.space4
        }

        // Words that left the line have no place: a layout has to put every view somewhere.
        let shown = Set(lines.flatMap { $0.parts.map(\.index) })
        for index in subviews.indices where !shown.contains(index) {
            subviews[index].place(at: CGPoint(x: bounds.maxX + 10_000, y: bounds.minY), proposal: .zero)
        }
    }

    private func size(_ part: (index: Int, width: CGFloat), _ subviews: Subviews) -> ViewDimensions {
        subviews[part.index].dimensions(in: ProposedViewSize(width: part.width, height: nil))
    }

    /// The height of a line whose parts stand on one baseline.
    private func tall(_ line: Line, _ subviews: Subviews) -> CGFloat {
        let sizes = line.parts.map { size($0, subviews) }
        let above = sizes.map { $0[.lastTextBaseline] }.max() ?? 0
        let below = sizes.map { $0.height - $0[.lastTextBaseline] }.max() ?? 0
        return above + below
    }

    private func lines(_ subviews: Subviews, room: CGFloat) -> [Line] {
        let roles = subviews.map { $0[PartKey.self] }
        var widths = subviews.map { $0.sizeThatFits(.unspecified).width.rounded(.up) }
        give(&widths, roles, room)

        var lines: [Line] = []
        var line = Line()
        for index in subviews.indices {
            let wide = min(widths[index], room)
            if wide == 0, roles[index] == .grow { continue }
            if !line.parts.isEmpty, line.taken + Theme.space14 + wide > room + Self.slack {
                lines.append(line)
                line = Line()
            }
            line.parts.append((index, wide))
        }
        if !line.parts.isEmpty { lines.append(line) }
        guard room.isFinite else { return lines }

        return lines.map { line in
            var line = line
            let taker = line.parts.firstIndex { roles[$0.index] == .grow } ?? line.parts.firstIndex { roles[$0.index] == .cut }
            let spare = max(0, room - line.taken)
            if let taker { line.parts[taker].width += spare }
            return line
        }
    }

    /// The widths of the cut part and of the quiet words that leave the others their place on the line.
    private func give(_ widths: inout [CGFloat], _ roles: [Part], _ room: CGFloat) {
        guard room.isFinite, let cut = roles.firstIndex(of: .cut) else { return }
        let natural = widths[cut]
        let words = roles.firstIndex(of: .grow)
        let others = widths.indices.filter { $0 != cut && $0 != words }.reduce(0) { $0 + widths[$1] + Theme.space14 }
        let said = words.map { widths[$0] + Theme.space14 } ?? 0
        guard natural + said + others > room + Self.slack else { return }
        if let words { widths[words] = 0 }
        widths[cut] = min(natural, max(Self.cutFloor, room - others))
    }
}

extension Flow {
    /// The two choices of a stage: one part of its top, twice as far from each other as the other parts.
    /// They go to a new line together, and one stands under the other where a line has no room for both.
    static var choices: Flow { Flow(gap: Theme.space14 * 2) }
}

extension View {
    /// How the part behaves in the top of a stage.
    func stageTop(_ part: StageTop.Part) -> some View {
        layoutValue(key: StageTop.PartKey.self, value: part)
    }
}
