import AikoKit
import SwiftUI

/// The edge of a zone that scrolls sideways (Keyline .kx-scroll): a line of muted, as thick as
/// ruleLine, along the left edge while something is hidden to the left, and along the right edge while
/// something is hidden to the right. With no scrollbar to see, the line says there is more. The twin
/// of ScrollEdges.cs.
struct ScrollEdges: ViewModifier {
    let offset: CGFloat
    let viewport: CGFloat
    let extent: CGFloat

    func body(content: Content) -> some View {
        let more = scrollMore(offset: Double(offset), viewport: Double(viewport), extent: Double(extent))
        content
            .overlay(alignment: .leading) { line(more.start) }
            .overlay(alignment: .trailing) { line(more.end) }
    }

    @ViewBuilder private func line(_ shown: Bool) -> some View {
        if shown {
            Theme.muted.frame(width: Theme.ruleLine).allowsHitTesting(false)
        }
    }
}

extension View {
    /// Says at its edges that a zone holds more to the left or to the right.
    func scrollEdges(offset: CGFloat, viewport: CGFloat, extent: CGFloat) -> some View {
        modifier(ScrollEdges(offset: offset, viewport: viewport, extent: extent))
    }
}

/// A zone that scrolls only sideways, with no scrollbar: the lines at its edges say there is more.
struct SidewaysScroll<Content: View>: View {
    let viewport: CGFloat
    let extent: CGFloat
    @ViewBuilder let content: () -> Content

    @Namespace private var zone
    @State private var start: CGFloat = 0

    var body: some View {
        let space = zone
        ScrollView(.horizontal, showsIndicators: false) {
            content().onGeometryChange(for: CGFloat.self, of: { $0.frame(in: .named(space)).minX }) { start = $0 }
        }
        .coordinateSpace(name: space)
        .scrollEdges(offset: -start, viewport: viewport, extent: extent)
    }
}
