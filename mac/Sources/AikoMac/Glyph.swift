import AikoKit
import SwiftUI

/// The sizes an icon of the window can have (D-506): the tokens IconSmall, IconBody and
/// IconLarge of DESIGN.md.
enum GlyphSize: CGFloat {
    case small = 12
    /// Beside a word of a chip or a list.
    case list = 14
    case medium = 16
    case large = 20
}

/// The one way the window draws an icon of the set (D-506, D-512). The twin of Glyph.cs.
///
/// An icon of the set is a filled shape on a 24 grid whose lines are one unit wide, so at 16 its
/// line would be two thirds of a point. Glyph gives the shape an outline of its own colour that
/// brings the line to Theme.iconLine, the line every rule and frame of the window has. One unit of
/// the grid is the side divided by the larger side of the shape, not always by 24: the cross of the
/// set is 17 units wide.
struct Glyph: View {
    let key: String
    let size: GlyphSize
    var tone: Color = Theme.muted

    /// The path of a shape in the style of the set that is not in the set, such as the gear of the
    /// title bar; nil for an icon of the set.
    private var data: String?

    init(_ key: String, _ size: GlyphSize, _ tone: Color = Theme.muted) {
        self.key = key
        self.size = size
        self.tone = tone
    }

    /// A shape drawn like an icon of the set from its own path, at a size of the set and with the
    /// line of the set. The gear of the title bar is one (D-512).
    init(path data: String, name: String, _ size: GlyphSize, _ tone: Color = Theme.muted) {
        self.init(name, size, tone)
        self.data = data
    }

    /// True when the set has an icon with this name, such as the icon a deck keeps.
    static func has(_ key: String) -> Bool {
        IconSet.paths[key] != nil
    }

    var body: some View {
        let shape = GlyphShape(outline: Self.shape(key, data), side: size.rawValue)
        // Even-odd, as Geometry.Parse fills on Windows: the hexagon is two outlines one in the other.
        ZStack {
            shape.fill(Lit(tone), style: FillStyle(eoFill: true))
            if shape.outlineWidth > 0 {
                shape.stroke(Lit(tone), style: StrokeStyle(lineWidth: shape.outlineWidth, lineJoin: .round))
            }
        }
        .frame(width: size.rawValue, height: size.rawValue)
    }

    /// The parsed shapes, once per icon: the deck panel shows all 52 at once.
    private static var shapes: [String: Path] = [:]

    private static func shape(_ key: String, _ own: String?) -> Path {
        if let known = shapes[key] {
            return known
        }

        guard let data = own ?? IconSet.paths[key] else {
            assertionFailure("No icon \(key) in assets/icons.")
            return Path()
        }

        let path = BarMarks.path(data)
        shapes[key] = path
        return path
    }
}

/// The shape of an icon placed in its square: the outline grows each line by its whole width, so
/// the shape with its outline fills the square when unit = (side - line) / (extent - 1).
private struct GlyphShape: Shape {
    let outline: Path
    let side: CGFloat

    private var extent: CGFloat {
        max(outline.boundingRect.width, outline.boundingRect.height)
    }

    private var unit: CGFloat {
        extent > 1 ? (side - Theme.iconLine) / (extent - 1) : side
    }

    /// The width of the outline in points, nothing when the line is thick enough already.
    var outlineWidth: CGFloat {
        max(0, Theme.iconLine - unit)
    }

    func path(in rect: CGRect) -> Path {
        let bounds = outline.boundingRect
        let left = rect.minX + (side - bounds.width * unit) / 2 - bounds.minX * unit
        let top = rect.minY + (side - bounds.height * unit) / 2 - bounds.minY * unit
        return outline.applying(CGAffineTransform(a: unit, b: 0, c: 0, d: unit, tx: left, ty: top))
    }
}
