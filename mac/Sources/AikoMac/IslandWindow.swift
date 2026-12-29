import AikoKit
import AppKit

/// The island: a small window stuck to an edge of the screen, above other windows and never taking
/// the focus. The twin of IslandWindow.xaml and IslandWindow.xaml.cs.
///
/// It holds the window and the mouse. What the island looks like is IslandView's work,
/// and where it goes is IslandPlacement's.
@MainActor
final class IslandWindow {
    private let panel: NSPanel
    private let view = IslandView()

    private var position = IslandPosition.default

    /// A click on the island: it opens the terminal window (D-399, D-425).
    var onClick: (() -> Void)?

    /// A click on the mark of "waits": the session that waits opens (D-364).
    var onWaitingClick: (() -> Void)?

    /// What the daily update check found. It goes into the words of the island, not its picture.
    var newerVersion: String? {
        get { view.newerVersion }
        set { view.newerVersion = newValue }
    }

    /// Raised after a drag, with the place the island ended up in.
    var onMoved: ((IslandPosition) -> Void)?

    init() {
        panel = NSPanel(
            contentRect: NSRect(x: 0, y: 0, width: 34, height: 34),
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false)

        panel.isFloatingPanel = true
        // Above ordinary windows and above the menu bar. Under the bar the window server keeps the
        // island out of the bar's whole strip, which is a point taller than the bar itself, and the
        // island could never touch it. Above the bar it can, and it never covers it: it starts where
        // the bar ends.
        panel.level = WindowOrder.onTop
        panel.backgroundColor = .clear
        panel.isOpaque = false
        panel.hasShadow = false
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.isMovableByWindowBackground = false

        // On every space, and out of Mission Control and Exposé: the island belongs to the edge of
        // the screen, not to a desk of windows.
        // .auxiliary and .stationary keep the island where it is when the wallpaper is clicked and
        // every window slides aside: it belongs to the edge of the screen, not to a desk of windows.
        // A spike measured it (RESEARCH, 2026-09-18): with .transient the pane slid away with them.
        panel.collectionBehavior = [.canJoinAllSpaces, .auxiliary, .stationary, .ignoresCycle, .fullScreenAuxiliary]
        panel.animationBehavior = .none

        view.onPress = { [weak self] at in self?.press(at: Screens.point(at)) }
        view.onDrag = { [weak self] at in self?.hold(at: Screens.point(at)) }
        view.onRelease = { [weak self] in self?.letGo() }
        panel.contentView = view
    }

    // ---- Showing the numbers ----

    func show(_ cards: [CardState], at position: IslandPosition) {
        self.position = position
        view.showLimits(cards)
        view.standAt(position.edge)

        fit(log: !panel.isVisible)

        if !panel.isVisible {
            panel.orderFrontRegardless()
        }
    }

    /// New numbers, for the tooltip.
    func update(_ cards: [CardState]) {
        view.showLimits(cards)
    }

    /// The face she has now, or one step of its way to another one (D-211). The island keeps its size.
    func draw(_ blend: FaceBlend) {
        view.blend = blend
    }

    func close() {
        landing.stop()
        slot?.close()
        slot = nil
        panel.orderOut(nil)
        panel.close()
    }

    /// Hidden while a full screen window is in front, if the settings ask for it (D-161).
    func hide(_ hidden: Bool) {
        if hidden {
            panel.orderOut(nil)
        } else if !panel.isVisible {
            panel.orderFrontRegardless()
        }
    }

    var isVisible: Bool { panel.isVisible }

    /// What the island draws, for a check that compares its pictures.
    var viewForCheck: NSView { view }
    var frame: NSRect { panel.frame }

    /// Where the slot of the landing is, for the self test. Nil when the island is not in hand.
    var landingSlot: NSRect? { slot.map(\.frame) }
    var edge: ScreenEdge { drag?.isDragging == true ? handEdge : position.edge }

    /// Shows the slot of the landing on an edge and leaves it there, so a person or a screenshot can
    /// look at it. Only the self test calls these two.
    func showSlotForCheck(on edge: ScreenEdge) {
        let size = view.wanted
        let work = Screens.work(under: Screens.box(panel.frame))
        let landing = IslandPlacement.place(
            IslandPosition(edge, position.along), Double(size.width), Double(size.height), work)

        let shown = IslandSlot()
        shown.place(on: landing, edge: edge)
        slot = shown
    }

    func hideSlotForCheck() {
        slot?.close()
        slot = nil
    }

    /// Whether the pointer, in screen points, is on the island. The card is at home over the island
    /// as well as over the menu bar icon (D-148).
    func holds(_ point: NSPoint) -> Bool {
        panel.isVisible && panel.frame.contains(point)
    }

    /// The island takes exactly the size of what it holds, and then goes back to its edge. Called
    /// on every frame of anything that changes its size.
    private func fit(log: Bool = false) {
        let size = view.wanted
        let work = workArea()
        let placed = IslandPlacement.shifted(
            IslandPlacement.place(position, size.width, size.height, work), position.edge, work, by: shift)

        panel.setFrame(Screens.rect(placed), display: true)
        view.frame = NSRect(origin: .zero, size: size)
        view.needsDisplay = true

        if log {
            Log.write(
                "island placed: work \(Int(work.x)),\(Int(work.y)) \(Int(work.width))x\(Int(work.height)), "
                + "size \(Int(size.width))x\(Int(size.height)), at \(Int(placed.x)),\(Int(placed.y)) "
                + "on the \(name(position.edge)) edge")
        }
    }

    private func workArea() -> Box {
        panel.frame.width > 0
            ? Screens.work(under: Screens.box(panel.frame))
            : Screens.work(over: Point(0, 0))
    }

    private func name(_ edge: ScreenEdge) -> String {
        switch edge {
        case .top: return "top"
        case .bottom: return "bottom"
        case .left: return "left"
        case .right: return "right"
        }
    }

    // ---- In hand: the island follows the pointer and a slot shows where it will land ----

    private var drag: IslandDrag?
    /// How many sessions wait, ended a turn, stopped and work: marks after the face.
    func showSessions(_ counts: SessionCounts) {
        view.sessions = counts
        if drag?.isDragging != true {
            fit()
        }
    }

    private var handEdge = ScreenEdge.top
    private var slot: IslandSlot?

    /// The island taken in hand at this point of the screen. The mouse calls it, and so does the
    /// self test, which drags the island from code without touching the person's mouse.
    func press(at cursor: Point) {
        endLanding()
        drag = IslandDrag(pressedAt: cursor, island: Screens.box(panel.frame))
    }

    func hold(at cursor: Point) {
        guard var held = drag else { return }

        let wasDragging = held.isDragging
        let dragging = held.hold(cursor)
        drag = held
        guard dragging else { return }

        if !wasDragging {
            startDrag()
        }

        let work = Screens.work(over: cursor)
        let edge = IslandPlacement.nearestEdge(cursor.x, cursor.y, work, handEdge)
        if edge != handEdge {
            // The island takes the height it has at the new edge while it is still in hand.
            handEdge = edge
            view.standAt(edge, docked: false)
        }

        let size = view.wanted
        let island = held.held(cursor, Extent(size.width, size.height))
        panel.setFrame(Screens.rect(island), display: true)
        view.frame = NSRect(origin: .zero, size: size)
        view.needsDisplay = true

        let wouldLand = IslandPlacement.dropAt(
            edge, island.centreX, island.centreY, island.width, island.height, work)
        slot?.place(
            on: IslandPlacement.place(wouldLand, island.width, island.height, work), edge: edge)
    }

    /// Lets the island go where it is, as the mouse button coming up would.
    func letGo() {
        guard let held = drag else { return }

        drag = nil
        slot?.close()
        slot = nil

        // A press that moved nothing is a click, and it opens the terminal window (D-399, D-425); on
        // the mark of "waits" it opens the session that waits.
        guard held.isDragging else {
            if view.onWaitingMark(panel.convertPoint(fromScreen: NSEvent.mouseLocation)) {
                onWaitingClick?()
            } else {
                onClick?()
            }
            return
        }

        let island = Screens.box(panel.frame)
        let work = Screens.work(under: island)
        position = IslandPlacement.dropAt(
            handEdge, island.centreX, island.centreY, island.width, island.height, work)
        view.standAt(position.edge)
        fit(log: true)
        snap()
        onMoved?(position)
    }

    private let landing = Tween()

    /// How far the island stands from its place while it lands; 0 at rest.
    private var shift = 0.0

    /// The island lands with a snap: in whole frames, shifted and then in its place. The window itself
    /// moves, so nothing on it is cut and its face and marks stay as they are.
    private func snap() {
        let count = Int(Theme.snapFrames)
        landing.run(Motion.screen, nil) { [weak self] share in
            guard let self else { return }
            let away = SpiceFrames.isShifted(SpiceFrames.frame(share, of: count), of: count) ? Double(Theme.shift) : 0
            guard away != self.shift else { return }
            self.shift = away
            self.fit()
        }
    }

    private func endLanding() {
        landing.stop()
        guard shift != 0 else { return }
        shift = 0
        fit()
    }

    private func startDrag() {
        handEdge = position.edge

        // In hand the island is a whole thing of its own: a line all round.
        view.standAt(handEdge, docked: false)
        slot = IslandSlot()

        // Both windows sit at the same level, so the island is ordered over the slot once it
        // appears: in hand it is the thing the person is holding.
        panel.orderFrontRegardless()
    }
}
