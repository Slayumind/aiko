import AikoKit
import AppKit

/// The small pictures of Aiko in one view, for --try-look: the menu bar icon on a dark and on a light
/// bar, the icon of the Dock, and the island folded, open, on the left edge and with a face. The app
/// draws each one itself, at its own size, with made-up numbers.
@MainActor
final class SmallLook: NSView {
    private static let main = card("Main", 31)
    private static let work = card("Work", 93)
    private static let step: CGFloat = 40

    private var islands: [IslandView] = []

    init() {
        super.init(frame: NSRect(x: 0, y: 0, width: 640, height: 420))
        let counts = SessionCounts(working: 2, waiting: 1, done: 1, stopped: 0, firstWaiting: nil)
        island(at: NSPoint(x: 12, y: 190)) { _ in }
        island(at: NSPoint(x: 100, y: 190)) { $0.unfold = 1 }
        island(at: NSPoint(x: 270, y: 190)) { $0.sessions = counts }
        for (at, face) in AikoFace.allCases.enumerated() {
            island(at: NSPoint(x: 200 + CGFloat(at) * 60, y: 250)) {
                $0.iconFrame = .wholeFace
                $0.face = FaceArt.draw(face, .dark, points: 24)
            }
        }
        island(at: NSPoint(x: 0, y: 250), edge: .left) { $0.sessions = counts }
    }

    @available(*, unavailable)
    required init?(coder: NSCoder) { nil }

    override var isFlipped: Bool { true }

    override func draw(_ dirtyRect: NSRect) {
        NSColor(white: 0.35, alpha: 1).setFill()
        bounds.fill()
        bar(y: 20, isLight: false)
        bar(y: 64, isLight: true)

        let badge = SessionBadge(kind: .waiting, count: 2)
        let dock: [NSImage] = [
            StatusIcon.image(size: 64, ring: Self.main.iconRow, dot: Self.work.iconRow, plate: .dock),
            StatusIcon.image(size: 64, ring: Self.main.iconRow, dot: Self.work.iconRow, badge: badge, plate: .dock),
        ] + AikoFace.allCases.map {
            StatusIcon.image(size: 64, ring: nil, dot: nil, frame: .wholeFace, face: FaceArt.draw($0, .dark, points: 64), plate: .dock)
        }
        for (at, image) in dock.enumerated() { put(image, NSPoint(x: 12 + CGFloat(at) * 68, y: 330)) }
    }

    /// The icon in every state on a bar as high as the menu bar.
    private func bar(y: CGFloat, isLight: Bool) {
        NSColor(white: isLight ? 0.93 : 0.12, alpha: 1).setFill()
        NSRect(x: 0, y: y, width: bounds.width, height: 30).fill()
        let size = MenuBarIcon.size
        let plate = IconPlate.forMenuBar(isLight: isLight)
        let icons: [NSImage] = [
            StatusIcon.image(size: size, ring: nil, dot: nil, plate: plate),
            StatusIcon.image(size: size, ring: Self.main.iconRow, dot: nil, plate: plate),
            StatusIcon.image(size: size, ring: Self.main.iconRow, dot: Self.work.iconRow, plate: plate),
            StatusIcon.image(size: size, ring: Self.card("Main", 80).iconRow, dot: Self.main.iconRow, plate: plate),
            StatusIcon.image(size: size, ring: Self.card("Main", 100).iconRow, dot: Self.main.iconRow, plate: plate),
            StatusIcon.image(size: size, ring: Self.main.iconRow, dot: nil, badge: SessionBadge(kind: .waiting, count: 2), plate: plate),
        ] + AikoFace.allCases.map {
            StatusIcon.image(size: size, ring: nil, dot: nil, frame: .wholeFace, face: FaceArt.draw($0, .dark, points: Double(size)), plate: plate)
        }
        for (at, image) in icons.enumerated() {
            put(image, NSPoint(x: 20 + CGFloat(at) * Self.step, y: y + (30 - size) / 2))
        }
    }

    private func put(_ image: NSImage, _ at: NSPoint) {
        image.draw(
            in: NSRect(origin: at, size: image.size), from: .zero, operation: .sourceOver, fraction: 1, respectFlipped: true, hints: nil)
    }

    private func island(at: NSPoint, edge: ScreenEdge = .top, _ change: (IslandView) -> Void) {
        let view = IslandView()
        view.show([Self.main, Self.work], edge: edge)
        change(view)
        view.frame = NSRect(origin: at, size: view.wanted)
        islands.append(view)
        addSubview(view)
    }

    private static func card(_ name: String, _ percent: Int) -> CardState {
        let now = Date()
        let window = LimitWindow(kind: .fiveHour, percent: percent, resetsAt: now.addingTimeInterval(7800))
        return .from(LimitSnapshot(environment: name, source: .statusLine, receivedAt: now, windows: [window]), now)
    }
}
