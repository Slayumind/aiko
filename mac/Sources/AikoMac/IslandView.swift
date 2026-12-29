import AikoKit
import AppKit

/// The island itself: the face of Aiko and the signs of the sessions with their numbers (D-673). It keeps
/// one shape: only a new mark of a session makes it wider. The limits are in its tooltip; the face says
/// only that one of them is near its end. The twin of IslandPanel.xaml and IslandPanel.xaml.cs.
///
/// It draws what IslandLayout worked out and answers the mouse; it decides nothing. Its y grows
/// downwards, as the layout counts, so the numbers can be drawn as they are.
@MainActor
final class IslandView: NSView {
    private var cards: [CardState] = []
    private var edge = ScreenEdge.top
    private var docked = true

    /// Named in the tooltip when the daily update check found one.
    var newerVersion: String?

    /// How many sessions wait, ended a turn, stopped and work (D-364): marks after the face.
    var sessions = SessionCounts.none {
        didSet {
            writeTip()
            needsDisplay = true
        }
    }

    /// The face she has now, or its way to another one (D-211).
    var blend = FaceBlend.whole(.fresh) {
        didSet { needsDisplay = true }
    }

    var onPress: ((NSPoint) -> Void)?
    var onDrag: ((NSPoint) -> Void)?
    var onRelease: (() -> Void)?

    override var isFlipped: Bool { true }

    /// Nothing here ever takes the focus.
    override var acceptsFirstResponder: Bool { false }

    /// The island answers a click even when another app is in front. Without this the first click
    /// would only bring Aiko forward, and Aiko has nothing to bring forward.
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    /// Docked means pressed against the edge. In hand the island is a whole thing of its own, with its face
    /// already in the place it has at the edge below.
    func standAt(_ edge: ScreenEdge, docked: Bool = true) {
        self.edge = edge
        self.docked = docked
        needsDisplay = true
    }

    /// The numbers of the limits, for the tooltip.
    func showLimits(_ cards: [CardState]) {
        self.cards = cards
        writeTip()
    }

    /// The numbers go in words: a face says nothing to a screen reader.
    private func writeTip() {
        tipText = TrayText.tooltip(cards, sessions: sessions, newerVersion: newerVersion)
        setAccessibilityLabel(tipText)
    }

    /// The size the island asks for as it stands.
    var wanted: NSSize {
        let size = islandFrame().size
        return NSSize(width: size.width, height: size.height)
    }

    private func islandFrame() -> IslandFrame {
        IslandLayout.frame(edge: edge, docked: docked, sessions: marks().map { Self.number($0.count).size })
    }

    /// The signs that have a session, in the order of the core.
    private func marks() -> [SessionMark] { sessions.marks.filter { $0.count > 0 } }

    private static func number(_ count: Int) -> Words {
        Words("\(count)")
    }

    /// Whether a point of the window is on the mark of "waits", with 4 points to spare around it as
    /// on Windows: a click there opens the session that waits.
    func onWaitingMark(_ point: NSPoint) -> Bool {
        guard let wide = IslandLayout.waitingPlace(islandFrame(), marks()) else { return false }
        let local = convert(point, from: nil)
        return local.x >= wide.x && local.x <= wide.right && local.y >= wide.y && local.y <= wide.bottom
    }

    // ---- Drawing ----

    override func draw(_ dirtyRect: NSRect) {
        let frame = islandFrame()

        // No shadow and no room around it, unlike the card: the island is pressed against the edge
        // of the screen, and has no line and no cut corner on that side.
        let shape = IslandPaint(size: Extent(bounds.width, bounds.height), line: frame.border)
        Theme.nsBackground.setFill()
        shape.inner.fill()
        Theme.nsHairline.setFill()
        shape.ring.fill()

        let face = NSRect(x: frame.face.x, y: frame.face.y, width: frame.face.width, height: frame.face.height)
        FacePaint.draw(blend, in: face) { FaceArt.draw($0, points: IslandLayout.faceSize) }
        drawMarks(frame)
    }

    /// The signs of the list of sessions, alone, each with its number (D-571, D-584).
    private func drawMarks(_ frame: IslandFrame) {
        for (spot, mark) in zip(frame.marks, marks()) {
            let field = NSRect(x: spot.sign.x, y: spot.sign.y, width: spot.sign.width, height: spot.sign.height)
            SignPaint.draw(mark.sign, in: field)
            Self.number(mark.count).draw(at: NSPoint(x: spot.number.x, y: spot.number.y))
        }
    }

    /// Some words of the island, measured and drawn with the same font.
    private struct Words {
        private let text: NSAttributedString

        init(_ text: String) {
            self.text = NSAttributedString(string: text, attributes: [
                .font: Theme.monoFont(Theme.textTiny), .foregroundColor: Theme.nsInk,
            ])
        }

        var size: Extent {
            let measured = text.size()
            return Extent(ceil(measured.width), ceil(measured.height))
        }

        func draw(at point: NSPoint) { text.draw(at: point) }
    }

    // ---- The mouse ----

    override func updateTrackingAreas() {
        super.updateTrackingAreas()
        for area in trackingAreas {
            removeTrackingArea(area)
        }

        addTrackingArea(NSTrackingArea(
            rect: .zero,
            options: [.mouseEnteredAndExited, .activeAlways, .inVisibleRect],
            owner: self,
            userInfo: nil))
    }

    /// The words of the numbers, shown in the tip of Aiko, as on the island of Windows.
    private var tipText = ""

    override func mouseEntered(with event: NSEvent) {
        Tips.hover(tipText, owner: ObjectIdentifier(self))
    }

    override func mouseExited(with event: NSEvent) {
        Tips.leave(owner: ObjectIdentifier(self))
    }

    override func mouseDown(with event: NSEvent) {
        Tips.leave(owner: ObjectIdentifier(self))
        onPress?(NSEvent.mouseLocation)
    }

    override func mouseDragged(with event: NSEvent) {
        onDrag?(NSEvent.mouseLocation)
    }

    override func mouseUp(with event: NSEvent) {
        onRelease?()
    }
}
