import AikoKit
import AppKit
import SwiftUI

/// One division of a flat bar: its colour at full brightness (a deck colour), its step of
/// brightness 0 to 4 (StepBars), how many divisions wide it is, and whether it is faded because
/// something else is selected. Tip is shown under the mouse. Group is the deck of the division: the
/// light of one deck veils the rest.
struct FlatDivision {
    var colour: Color
    var level: Int
    var width: Double = 1
    var dim = false
    var tip: String?
    var tag: BarBlock?
    var group: String?
    /// A place of the norm that nobody took: a thin line of barTrack across the middle.
    var isFree = false

    /// A free place of the norm that nobody took.
    static func free(_ width: Double = 1) -> FlatDivision {
        FlatDivision(colour: Theme.barTrack, level: StepBars.levels - 1, width: width, isFree: true)
    }

    /// The divisions of a column laid out by the core: colourOf gives the colour of a group, lit
    /// whether a block stays in its colour while something is selected.
    static func from(_ blocks: [BarBlock], _ colourOf: (String) -> Color, lit: ((BarBlock) -> Bool)? = nil) -> [FlatDivision] {
        blocks.map { block in
            guard let group = block.group else { return free() }
            return FlatDivision(
                colour: colourOf(group), level: block.level,
                dim: lit.map { !$0(block) } ?? false, tag: block, group: group)
        }
    }
}

/// A flat bar (D-550, D-551, Keyline): divisions as plain fills with one gap, barGap, between every two
/// of them. No frame, no glow, no corners. A division is never filled in part: it shows its colour at the
/// opacity of its step, stepOpen, stepQuarter, stepHalf, stepMost or whole. A free place of the norm is a
/// thin line of barTrack across the middle, and an empty bar is a line of barTrack at its foot. The twin
/// of FlatBar.cs.
struct FlatBar: View {
    let divisions: [FlatDivision]
    var thickness = Theme.barThick
    /// The divisions run down from the top instead of from the left: a column of the dashboard.
    var down = false
    /// The deck in the light: the divisions of the others go under the veil (Spotlight).
    var spot: String?
    var clicked: ((FlatDivision) -> Void)?

    @Environment(\.displayScale) private var scale

    /// The line of a free place.
    private static let freeLine: CGFloat = 2

    var body: some View {
        GeometryReader { box in
            let boxes = Self.boxes(divisions, in: box.size, down: down, scale: scale)
            ZStack(alignment: .topLeading) {
                if divisions.isEmpty {
                    Rectangle().fill(Theme.barTrack)
                        .frame(width: down ? Theme.ruleLine : box.size.width, height: down ? box.size.height : Theme.ruleLine)
                        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomLeading)
                }
                ForEach(Array(divisions.enumerated()), id: \.offset) { at, division in
                    Rectangle()
                        .fill(division.colour.opacity(Self.stepShare[min(max(division.level, 0), Self.stepShare.count - 1)]))
                        .frame(
                            maxWidth: division.isFree && down ? Self.freeLine : .infinity,
                            maxHeight: division.isFree && !down ? Self.freeLine : .infinity)
                        .overlay(Theme.background.opacity(division.dim ? 1 - Theme.shadeShare : 0))
                        .veiled(spot != nil && division.group != spot)
                        .frame(width: boxes[at].width, height: boxes[at].height)
                        .tip(division.tip ?? "")
                        .onTapGesture { clicked?(division) }
                        .allowsHitTesting(division.tip != nil || clicked != nil)
                        // Last, so the pointer finds the division where it is drawn.
                        .offset(x: boxes[at].minX, y: boxes[at].minY)
                }
            }
        }
        .frame(height: down ? nil : thickness)
    }

    /// Where each division stands, both edges on whole pixels of the screen. The gap is counted from the
    /// pixel where the last division ended, so rounding changes a width and never a gap.
    static func boxes(_ divisions: [FlatDivision], in size: CGSize, down: Bool, scale: CGFloat) -> [CGRect] {
        let length = down ? size.height : size.width
        let units = divisions.map(\.width).reduce(0, +)
        let gap = gap(length * scale, divisions.count, scale)
        let room = max(0, length - gap * CGFloat(max(0, divisions.count - 1)))
        func snap(_ at: CGFloat) -> CGFloat { (at * scale).rounded() / scale }
        var ideal: CGFloat = 0
        var start: CGFloat = 0
        return divisions.enumerated().map { at, division in
            ideal += (at == 0 ? 0 : gap) + (units > 0 ? room * division.width / units : 0)
            let end = max(start, snap(ideal))
            defer { start = end + gap }
            return down
                ? CGRect(x: 0, y: start, width: size.width, height: end - start)
                : CGRect(x: start, y: 0, width: end - start, height: size.height)
        }
    }

    /// The one gap of the bar, a whole number of pixels. A division keeps at least one pixel, so in a full
    /// bar the gap gives way first: to one pixel, then to none (Keyline).
    private static func gap(_ pixels: CGFloat, _ count: Int, _ scale: CGFloat) -> CGFloat {
        [DashHeights.gap(Theme.barGap, scale), 1 / scale]
            .first { pixels - CGFloat(count - 1) * $0 * scale >= CGFloat(count) } ?? 0
    }

    /// How much of its colour a division shows at each step; the rest is the ground.
    private static let stepShare = [Theme.stepOpen, Theme.stepQuarter, Theme.stepHalf, Theme.stepMost, 1]
}

extension View {
    /// The light of one deck (D-595), one rule on every screen: what is not lit goes under a veil of
    /// the ground, and only the opacity of the veil moves. The twin of Spotlight.cs.
    func veiled(_ on: Bool) -> some View {
        overlay {
            Theme.background
                .opacity(on ? 1 - Theme.shadeShare : 0)
                .allowsHitTesting(false)
                .animation(Motion.curve(Motion.standard, Motion.hover), value: on)
        }
    }

    /// The same veil over what is not chosen while something else is (D-609), already down: the
    /// screen changes as a whole.
    func shaded(_ on: Bool) -> some View {
        overlay { Theme.background.opacity(on ? 1 - Theme.shadeShare : 0).allowsHitTesting(false) }
    }
}
