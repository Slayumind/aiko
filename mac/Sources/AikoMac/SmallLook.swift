import AikoKit
import AppKit

/// The small pictures of Aiko in one view, for --try-look: every face in the menu bar on a dark and on a
/// light bar, on the island and in the Dock, two of them halfway to another face, and the number of those
/// who wait. The app draws each one itself, at its own size.
@MainActor
final class SmallLook: NSView {
    private static let step: CGFloat = 40

    private static let looks = AikoFace.allCases.map(FaceBlend.whole)
        + [FaceBlend(.fresh, .waiting, 0.5), FaceBlend(.working, .error, 0.5)]
    private static let badge = SessionBadge(kind: .waiting, count: 2)

    private var islands: [IslandView] = []

    init() {
        super.init(frame: NSRect(x: 0, y: 0, width: 700, height: 420))
        let counts = SessionCounts(working: 2, waiting: 1, done: 1, stopped: 0, firstWaiting: nil)
        for (at, look) in Self.looks.enumerated() {
            island(at: NSPoint(x: 12 + CGFloat(at) * 60, y: 190)) { $0.blend = look }
        }
        island(at: NSPoint(x: 12, y: 250)) { $0.sessions = counts }
        island(at: NSPoint(x: 200, y: 250), docked: false) { $0.sessions = counts }
        island(at: NSPoint(x: 0, y: 300), edge: .left) { $0.sessions = counts }
        island(at: NSPoint(x: 200, y: 300), edge: .left) { _ in }
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { nil }

    override var isFlipped: Bool { true }

    override func draw(_ dirtyRect: NSRect) {
        NSColor(white: 0.35, alpha: 1).setFill()
        bounds.fill()
        bar(y: 20, isLight: false)
        bar(y: 64, isLight: true)

        let dock = [StatusIcon.dock(size: 64, .whole(.fresh), badge: Self.badge)] + Self.looks.map { StatusIcon.dock(size: 64, $0) }
        for (at, image) in dock.enumerated() { put(image, NSPoint(x: 12 + CGFloat(at) * 68, y: 350)) }
    }

    /// The icon in every state on a bar as high as the menu bar.
    private func bar(y: CGFloat, isLight: Bool) {
        NSColor(white: isLight ? 0.93 : 0.12, alpha: 1).setFill()
        NSRect(x: 0, y: y, width: bounds.width, height: 30).fill()
        let size = MenuBarIcon.size
        let icons = Self.looks.map { StatusIcon.menuBar(size: size, $0) } + [StatusIcon.menuBar(size: size, .whole(.fresh), badge: Self.badge)]
        for (at, image) in icons.enumerated() {
            put(image, NSPoint(x: 20 + CGFloat(at) * Self.step, y: y + (30 - size) / 2))
        }
    }

    private func put(_ image: NSImage, _ at: NSPoint) {
        image.draw(
            in: NSRect(origin: at, size: image.size), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
    }

    private func island(at: NSPoint, edge: ScreenEdge = .top, docked: Bool = true, _ change: (IslandView) -> Void) {
        let view = IslandView()
        view.standAt(edge, docked: docked)
        change(view)
        view.frame = NSRect(origin: at, size: view.wanted)
        islands.append(view)
        addSubview(view)
    }
}
