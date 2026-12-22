import AikoKit
import AppKit

/// The slot on the edge where the island in hand will land (D-161): an open contour of Ink, the
/// corners of a large [ ], on Scrim. The side at the screen edge is open, as the island has no line
/// there.
///
/// A window of its own, because it sits on the edge while the island is somewhere else. It never
/// takes the focus or a click, and it exists only while the island is in hand. The twin of
/// IslandSlot.cs.
@MainActor
final class IslandSlot {
    private let panel: NSPanel
    private let contour = Contour()
    private let glide = Tween()
    private var edge: ScreenEdge?

    init() {
        panel = NSPanel(
            contentRect: NSRect(x: 0, y: 0, width: 10, height: 10),
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false)

        panel.isFloatingPanel = true
        // The same level as the island. Lower than that, macOS pushes the slot out of the menu bar's
        // strip and it cannot touch the top edge (RESEARCH, 2026-09-18); the island is ordered above
        // it anyway while it is in hand.
        panel.level = WindowOrder.onTop
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = false
        panel.ignoresMouseEvents = true
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        // .auxiliary and .stationary keep the island where it is when the wallpaper is clicked and
        // every window slides aside: it belongs to the edge of the screen, not to a desk of windows.
        // A spike measured it (RESEARCH, 2026-09-18): with .transient the pane slid away with them.
        panel.collectionBehavior = [.canJoinAllSpaces, .auxiliary, .stationary, .ignoresCycle, .fullScreenAuxiliary]
        panel.animationBehavior = .none
        panel.contentView = contour
    }

    /// Moves the slot to where the island would land. A new edge glides there; sliding along the
    /// same edge follows the pointer at once, which is what keeps it feeling attached.
    func place(on landing: Box, edge: ScreenEdge) {
        let moving = self.edge != nil && self.edge != edge
        self.edge = edge
        contour.brackets = IslandLayout.slot(edge, Extent(landing.width, landing.height), corner: Double(Theme.slotCorner))

        let place = Screens.rect(landing)
        if panel.isVisible, moving, !Motion.reduceMotion {
            let from = panel.frame.origin
            glide.run(Motion.screen, Motion.standard) { [panel] share in
                panel.setFrame(
                    NSRect(
                        x: from.x + ((place.minX - from.x) * share),
                        y: from.y + ((place.minY - from.y) * share),
                        width: place.width,
                        height: place.height),
                    display: true)
            }
            return
        }

        glide.stop()
        panel.setFrame(place, display: true)

        if !panel.isVisible {
            panel.orderFrontRegardless()
        }
    }

    func close() {
        glide.stop()
        panel.orderOut(nil)
        panel.close()
    }

    var frame: NSRect { panel.frame }
    var isVisible: Bool { panel.isVisible }

    /// Draws what IslandLayout worked out. Its y grows downwards, as the layout counts.
    private final class Contour: NSView {
        var brackets: [Box] = [] {
            didSet { needsDisplay = true }
        }

        override var isFlipped: Bool { true }

        override func draw(_ dirtyRect: NSRect) {
            Theme.nsScrim.setFill()
            bounds.fill()
            Theme.nsInk.setFill()
            for line in brackets {
                NSRect(x: line.x, y: line.y, width: line.width, height: line.height).fill()
            }
        }
    }
}
