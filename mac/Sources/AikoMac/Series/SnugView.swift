import SwiftUI

/// A part of the window made with AppKit constraints that is as tall as what it says: it tells its
/// height, before the zoom, each time its words or its width change.
struct SnugView<Content: View>: View {
    let height: (CGFloat) -> Void
    @ViewBuilder let content: () -> Content

    var body: some View {
        content()
            .fixedSize(horizontal: false, vertical: true)
            .onGeometryChange(for: CGFloat.self, of: { $0.size.height }) { height($0) }
            .frame(maxHeight: .infinity, alignment: .top)
    }
}
