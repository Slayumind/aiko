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

    /// A free place of the norm that nobody took.
    static func free(_ width: Double = 1) -> FlatDivision {
        FlatDivision(colour: Theme.raised, level: -1, width: width)
    }

    /// The divisions of a column laid out by the core: colourOf gives the colour of a group, lit
    /// whether a block stays in its colour while something is selected.
    static func from(_ blocks: [BarBlock], _ colourOf: (String) -> Color, lit: ((BarBlock) -> Bool)? = nil) -> [FlatDivision] {
        blocks.map { block in
            guard let group = block.group else { return free(Double(block.width)) }
            return FlatDivision(
                colour: colourOf(group), level: block.level, width: Double(block.width),
                dim: lit.map { !$0(block) } ?? false, tag: block, group: group)
        }
    }
}

/// A flat bar (D-550, D-551): divisions as plain fills with 2 between them, no frame, no glow, no
/// corners. A division is never filled in part: its brightness steps 30, 47, 65, 82 and 100 % of its
/// colour over the ground. A free place of the norm is Raised, and an empty bar is a line of one
/// point in BarTrack. The twin of FlatBar.cs.
struct FlatBar: View {
    let divisions: [FlatDivision]
    var thickness = Theme.barThick
    /// The divisions run down from the top instead of from the left: a column of the dashboard.
    var down = false
    /// The deck in the light: the divisions of the others go under the veil (Spotlight).
    var spot: String?
    var clicked: ((FlatDivision) -> Void)?

    var body: some View {
        GeometryReader { box in
            let boxes = Self.boxes(divisions, in: box.size, down: down)
            ZStack(alignment: .topLeading) {
                if divisions.isEmpty {
                    Rectangle().fill(Theme.barTrack)
                        .frame(width: down ? Theme.ruleLine : box.size.width, height: down ? box.size.height : Theme.ruleLine)
                        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .bottomLeading)
                }
                ForEach(Array(divisions.enumerated()), id: \.offset) { at, division in
                    Rectangle()
                        .fill(Self.stepped(division.colour, division.level))
                        .overlay(Theme.background.opacity(division.dim ? 1 - Theme.shadeShare : 0))
                        .veiled(spot != nil && division.group != spot)
                        .frame(width: boxes[at].width, height: boxes[at].height)
                        .offset(x: boxes[at].minX, y: boxes[at].minY)
                        .tip(division.tip ?? "")
                        .onTapGesture { clicked?(division) }
                        .allowsHitTesting(division.tip != nil || clicked != nil)
                }
            }
        }
        .frame(width: down ? thickness : nil, height: down ? nil : thickness)
    }

    /// Where each division stands, both edges on whole points so the gaps stay even.
    static func boxes(_ divisions: [FlatDivision], in size: CGSize, down: Bool) -> [CGRect] {
        let length = down ? size.height : size.width
        let units = divisions.map(\.width).reduce(0, +)
        let room = max(0, length - Theme.barGap * CGFloat(max(0, divisions.count - 1)))
        var from: CGFloat = 0
        return divisions.map { division in
            let part = units > 0 ? room * division.width / units : 0
            let start = from.rounded()
            let end = (from + part).rounded()
            from += part + Theme.barGap
            return down
                ? CGRect(x: 0, y: start, width: size.width, height: max(0, end - start))
                : CGRect(x: start, y: 0, width: max(0, end - start), height: size.height)
        }
    }

    /// How much of its colour a division shows at each step; the rest is the ground.
    private static let stepShare = [0.30, 0.47, 0.65, 0.82, 1.0]

    private static var mixed: [Step: Color] = [:]

    private struct Step: Hashable {
        let colour: Color
        let level: Int
    }

    /// The colour of a division at its step, mixed over the ground in OKLab as the mockups mix it.
    /// A free place (level -1) keeps its own.
    static func stepped(_ colour: Color, _ level: Int) -> Color {
        if level < 0 { return colour }
        let step = Step(colour: colour, level: min(level, stepShare.count - 1))
        if let known = mixed[step] { return known }
        let made = Oklab.mix(Theme.background, colour, stepShare[step.level])
        mixed[step] = made
        return made
    }
}

/// Mixing two colours in OKLab, as CSS color-mix(in oklab) does: the steps of brightness of the
/// mockups come out the same. SwiftUI has it only from macOS 15. The twin of Oklab in FlatBar.cs.
enum Oklab {
    /// share of the second colour, 0 to 1.
    static func mix(_ from: Color, _ to: Color, _ share: Double) -> Color {
        let (a, b) = (lab(from), lab(to))
        let mixed = zip(a, b).map { $0 + ($1 - $0) * min(max(share, 0), 1) }
        let l = pow(mixed[0] + 0.3963377774 * mixed[1] + 0.2158037573 * mixed[2], 3)
        let m = pow(mixed[0] - 0.1055613458 * mixed[1] - 0.0638541728 * mixed[2], 3)
        let s = pow(mixed[0] - 0.0894841775 * mixed[1] - 1.2914855480 * mixed[2], 3)
        return Color(
            .sRGB,
            red: gamma(4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s),
            green: gamma(-1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s),
            blue: gamma(-0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s))
    }

    private static func lab(_ colour: Color) -> [Double] {
        let parts = NSColor(colour).usingColorSpace(.sRGB) ?? .black
        let (r, g, b) = (linear(parts.redComponent), linear(parts.greenComponent), linear(parts.blueComponent))
        let l = cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
        let m = cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
        let s = cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
        return [
            0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s,
        ]
    }

    private static func linear(_ c: Double) -> Double { c <= 0.04045 ? c / 12.92 : pow((c + 0.055) / 1.055, 2.4) }

    private static func gamma(_ linear: Double) -> Double {
        let c = min(max(linear, 0), 1)
        return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(c, 1 / 2.4) - 0.055
    }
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
