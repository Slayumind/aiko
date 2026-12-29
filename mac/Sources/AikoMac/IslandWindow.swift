import AikoKit
import AppKit

/// The island: a small window stuck to an edge of the screen, above other windows and never taking
/// the focus. The twin of IslandWindow.xaml and IslandWindow.xaml.cs.
///
/// It holds the window, the mouse and the timers. What the island looks like is IslandView's work,
/// and where it goes is IslandPlacement's.
@MainActor
final class IslandWindow {
    private let panel: NSPanel
    private let view = IslandView()

    private var position = IslandPosition.default
    private var cards: [CardState] = []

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
            contentRect: NSRect(x: 0, y: 0, width: 66, height: 34),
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

        view.onEnter = { [weak self] in self?.pointerCame() }
        view.onLeave = { [weak self] in self?.pointerLeft() }
        view.onPress = { [weak self] at in self?.press(at: Screens.point(at)) }
        view.onDrag = { [weak self] at in self?.hold(at: Screens.point(at)) }
        view.onRelease = { [weak self] in self?.letGo() }
        panel.contentView = view
    }

    // ---- Showing the numbers ----

    func show(_ cards: [CardState], at position: IslandPosition) {
        self.position = position
        self.cards = cards
        view.show(cards, edge: position.edge)

        fit(log: !panel.isVisible)

        if !panel.isVisible {
            panel.orderFrontRegardless()
        }
    }

    func update(_ cards: [CardState]) {
        let risen = IslandReveal.risen(self.cards, cards)
        self.cards = cards

        // New numbers while the island is in hand change the rings, never where it is.
        if drag?.isDragging == true {
            view.show(cards, edge: handEdge, docked: false)
            return
        }

        view.show(cards, edge: position.edge)
        fit()

        if !risen.isEmpty {
            reveal(risen)
        }
    }

    func close() {
        revealEnds?.invalidate()
        unfolding.stop()
        landing.stop()
        view.endSpice()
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

    // ---- Unfolding (D-161): on a hover, and by itself for a moment when a limit crosses a line ----

    private let unfolding = Tween()
    private var revealEnds: Timer?
    private var revealing = false

    var isUnfolded: Bool { view.unfold > 0.5 }

    /// Opens or closes the percentages. The window follows its own size while they slide, one frame
    /// at a time, and stops the moment they are done: no frames while nothing moves.
    func unfold(_ open: Bool, animate: Bool = true) {
        let to = open ? 1.0 : 0.0
        guard view.unfold != to || unfolding.isRunning else { return }

        let from = view.unfold
        guard animate else {
            unfolding.stop()
            view.unfold = to
            fit()
            return
        }

        unfolding.run(Motion.screen, Motion.standard) { [weak self] share in
            guard let self else { return }
            self.view.unfold = from + ((to - from) * share)
            self.fit()
        } done: { [weak self] in
            self?.glitchRisen()
        }
    }

    /// The environments whose percentage breaks once the island is open and the words can be seen.
    private var risen: [String] = []

    private func glitchRisen() {
        if isUnfolded {
            view.glitch(risen)
        }
        risen = []
    }

    /// Opens the island for a moment without a hover, so numbers that just reached a step of their
    /// limit are seen.
    private func reveal(_ risen: [String]) {
        self.risen = risen
        revealing = true
        revealEnds?.invalidate()
        revealEnds = Timer.scheduledTimer(withTimeInterval: IslandReveal.showFor, repeats: false) { _ in
            MainActor.assumeIsolated {
                self.revealing = false
                if !self.pointerIsOver {
                    self.unfold(false)
                }
            }
        }

        unfold(true)
        if !unfolding.isRunning {
            glitchRisen()
        }
    }

    // ---- The mouse ----

    private var pointerIsOver: Bool { holds(NSEvent.mouseLocation) }

    private func pointerCame() {
        guard drag == nil else { return }

        unfold(true)
    }

    private func pointerLeft() {
        if !revealing, drag == nil {
            unfold(false)
        }
    }

    // ---- In hand: the island follows the pointer and a slot shows where it will land ----

    private var drag: IslandDrag?
    /// How many sessions wait, ended a turn, stopped and work: marks after the rings.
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
        view.endSpice()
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
            // The rings lay themselves out for the new edge while the island is still in hand.
            handEdge = edge
            view.show(cards, edge: edge, docked: false)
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
        view.show(cards, edge: position.edge)
        fit(log: true)
        snap()
        onMoved?(position)
    }

    private let landing = Tween()

    /// How far the island stands from its place while it lands; 0 at rest.
    private var shift = 0.0

    /// The island lands with a snap: in whole frames, shifted and then in its place. The window itself
    /// moves, so nothing on it is cut and its rings and numbers stay as they are.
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
        revealing = false
        revealEnds?.invalidate()
        unfold(false, animate: false)
        handEdge = position.edge

        // In hand the island is a whole thing of its own: a line all round.
        view.show(cards, edge: handEdge, docked: false)
        slot = IslandSlot()

        // Both windows sit at the same level, so the island is ordered over the slot once it
        // appears: in hand it is the thing the person is holding.
        panel.orderFrontRegardless()
    }

    // ---- The face (D-211) ----

    /// One moment of the way to a face and back. The island changes size with it, so the window
    /// follows for the length of the fade.
    func face(_ frame: IconFrame, picture: FacePicture?) {
        view.iconFrame = frame
        view.face = picture

        if drag?.isDragging == true {
            view.needsDisplay = true
            return
        }

        fit()
    }
}
