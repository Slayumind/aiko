import AikoKit
import AppKit

/// The paths of the island and of the slot it lands in, from the points of IslandLayout. The twin of
/// IslandShape.cs.
@MainActor
struct IslandPaint {
    /// The cut of a small plate at the edge of the screen (Keyline, cutSmall).
    static let cut = Double(Theme.cutSmall)

    let outer: NSBezierPath
    let inner: NSBezierPath

    /// The line alone: what lies between the two outlines.
    let ring: NSBezierPath

    init(size: Extent, line: Edges) {
        let box = Box(0, 0, size.width, size.height)
        let cut = min(Self.cut, min(size.width, size.height) / 2)
        outer = Self.path(IslandLayout.outline(box, line, cut: cut))
        inner = Self.path(IslandLayout.inline(box, line, cut: cut))
        ring = NSBezierPath()
        ring.append(outer)
        ring.append(inner)
        ring.windingRule = .evenOdd
    }

    private static func path(_ points: [AikoKit.Point]) -> NSBezierPath {
        let path = NSBezierPath()
        for (at, point) in points.enumerated() {
            let place = NSPoint(x: point.x, y: point.y)
            if at == 0 { path.move(to: place) } else { path.line(to: place) }
        }
        path.close()
        return path
    }
}
