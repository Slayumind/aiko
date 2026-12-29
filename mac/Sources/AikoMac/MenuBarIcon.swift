import AikoKit
import AppKit

/// The icon in the menu bar. It draws the face of Aiko or the number of those who wait, keeps the tooltip,
/// and says what the mouse did. What the words are and what a click means is not its business: it asks for
/// the tooltip, and calls back. The twin of TrayIcon.cs.
@MainActor
final class MenuBarIcon: NSResponder {
    static let size: CGFloat = 18

    /// Where the words come from. Set by the shell before the icon is added.
    var tooltip: () -> String = { "" }

    /// The face being played, shared with the island: Aiko is in one place at a time.
    var faces: FacePlay?

    /// A left click on the icon.
    var onClick: (() -> Void)?

    /// A right click: the menu is asked for.
    var onMenu: (() -> Void)?

    private var statusItem: NSStatusItem?

    var isShown: Bool { statusItem != nil }

    func add() {
        guard statusItem == nil else { return }

        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem = item

        if let button = item.button {
            button.target = self
            button.action = #selector(clicked)
            button.sendAction(on: [.leftMouseUp, .rightMouseUp])
        }

        redraw()
        updateTooltip()
    }

    func remove() {
        guard let statusItem else { return }
        NSStatusBar.system.removeStatusItem(statusItem)
        self.statusItem = nil
    }

    /// The numbers of the limits are in the tooltip alone: a face says only that one of them is near its end,
    /// and nothing to a screen reader.
    func updateTooltip() {
        statusItem?.button?.toolTip = tooltip()
    }

    /// One step of the way to another face, or another number: only the picture changes, not the tooltip.
    func redraw() {
        statusItem?.button?.image = StatusIcon.menuBar(size: Self.size, faces?.blend ?? .whole(.fresh), badge: badge)
    }

    /// The sign of the sessions (D-409): how many wait for the person. It takes the whole icon.
    var badge = SessionBadge.none {
        didSet {
            if badge != oldValue { redraw() }
        }
    }

    /// Where the menu bar put our icon, in screen points. Empty before the menu bar has placed it,
    /// and while Aiko lives on the island instead.
    var frame: NSRect? {
        guard let frame = statusItem?.button?.window?.frame, frame.width > 0 else { return nil }
        return frame
    }

    /// The menu under the icon. The call returns when the menu closes.
    func show(_ menu: NSMenu) {
        statusItem?.menu = menu
        statusItem?.button?.performClick(nil)
        statusItem?.menu = nil
    }

    /// What a self test reads back.
    var tooltipForCheck: String { statusItem?.button?.toolTip ?? "" }
    var pictureForCheck: Data? { statusItem?.button?.image?.tiffRepresentation }

    @objc private func clicked() {
        if NSApp.currentEvent?.type == .rightMouseUp {
            onMenu?()
        } else {
            onClick?()
        }
    }
}
