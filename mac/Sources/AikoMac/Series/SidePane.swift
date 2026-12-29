import AikoKit
import AppKit

/// A side panel of the window whose width the person sets (D-560): the list of sessions at the left and
/// the work of a session at the right take their width, their handle and their slide from here. The room
/// slides and cuts; its inside keeps its width, so it is cut, not squeezed. The twin of SidePane.cs; a
/// screen of the Office has the same rule in StageSplit.
@MainActor
final class SidePane {
    /// The window the panel stands in: its width before the zoom, and the zoom.
    typealias Room = (width: CGFloat, zoom: CGFloat)

    private let pane: Pane
    private let onRight: Bool
    private let memory: PaneMemory
    private let window: () -> Room
    private let place: () -> Void
    private let folded: () -> Void

    let room: NSLayoutConstraint
    let inside: NSLayoutConstraint

    /// The line of the panel under the mouse; the window puts it over the edge of the room.
    var handle: NSView?

    /// place: the owner puts the panel at its width again: the owner alone knows whether it is folded.
    /// folded: the line was let go past the edge: the panel folds away or goes, as the owner decides.
    init(
        _ pane: Pane, onRight: Bool, holder: NSView, inside: NSView, memory: PaneMemory, window: @escaping () -> Room,
        place: @escaping () -> Void, folded: @escaping () -> Void
    ) {
        self.pane = pane
        self.onRight = onRight
        self.memory = memory
        self.window = window
        self.place = place
        self.folded = folded
        room = holder.widthAnchor.constraint(equalToConstant: 0)
        self.inside = inside.widthAnchor.constraint(equalToConstant: 0)
    }

    /// The panel stands or slides to its width; folded, its room is gone and its inside keeps the width.
    func stand(folded: Bool, slide: Bool) {
        let width = scaled(memory.shown(pane, window: window().width))
        inside.constant = width
        move(to: folded ? 0 : width, slide: slide)
    }

    func divider() -> PaneDivider {
        PaneDivider(
            panelOnRight: onRight,
            startWidth: { [weak self] in self.map { $0.memory.shown($0.pane, window: $0.window().width) } ?? 0 },
            dragged: { [weak self] width, dropped in self?.drag(width, dropped) },
            reset: { [weak self] in
                guard let self else { return }
                self.memory.reset(self.pane)
                self.place()
            })
    }

    private func drag(_ width: CGFloat, _ dropped: Bool) {
        let drop = PaneWidths.dropped(width, window: window().width)
        guard dropped else {
            if !drop.folded { inside.constant = scaled(CGFloat(drop.width)) }
            room.constant = scaled(CGFloat(drop.width))
            return
        }
        if drop.folded {
            folded()
        } else {
            memory.keep(pane, drop.width)
            place()
        }
    }

    private func scaled(_ width: CGFloat) -> CGFloat { (width * window().zoom).rounded() }

    /// The room goes to a width, at once or sliding over the time of a screen.
    private func move(to width: CGFloat, slide: Bool) {
        guard room.constant != width else { return }
        guard slide, !Motion.reduceMotion else {
            room.constant = width
            return
        }
        NSAnimationContext.runAnimationGroup { context in
            context.duration = Motion.screen
            context.timingFunction = Motion.timing(Motion.standard)
            context.allowsImplicitAnimation = true
            room.animator().constant = width
            (room.firstItem as? NSView)?.window?.contentView?.layoutSubtreeIfNeeded()
        }
    }
}
