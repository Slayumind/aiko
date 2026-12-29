import AikoKit
import AppKit

/// The picture of Aiko in the Dock while her window is open: the rings of the menu bar icon on a
/// dark plate as large as the app icon (D-617), and the face in their place at the same moments. With the window
/// closed the Dock has the icon file again. The number of waiting sessions is a flat square in the
/// corner, in the colour of the most important state: the badge of macOS is always red, and red means
/// danger here.
///
/// The twin of TaskbarButton.cs on Windows. macOS takes the picture as it is, so there is nothing
/// here about pins, app ids or icons that live on after they were replaced.
@MainActor
final class DockIcon {
    /// Points. The Dock grows to 128 points under the mouse, and macOS draws the vectors again for
    /// each size it asks for.
    static let size: CGFloat = 128

    /// The least time between two pictures of a face on its way. Each one goes to the Dock, another
    /// program, so the Dock gets about as many as the tray of Windows and not one for every frame
    /// of the screen.
    private static let step: TimeInterval = 1.0 / 30

    /// Where the rows come from. Set by the shell.
    var rows: () -> (ring: CardRow?, dot: CardRow?) = { (nil, nil) }

    /// The face being played, shared with the menu bar icon and the island: Aiko is in one place at
    /// a time.
    var faces: FacePlay?

    /// Who waits for the person (D-409).
    var badge = SessionBadge.none {
        didSet {
            if isShown, badge != oldValue { give() }
        }
    }

    private(set) var isShown = false
    private var lastRows: (ring: CardRow?, dot: CardRow?) = (nil, nil)
    private var given: Look?
    private var givenAt: TimeInterval = 0

    /// How many pictures the Dock was given, for --try-dock.
    private(set) var picturesForCheck = 0

    /// All that the picture is made of: the same look is not given twice. Only the percent and the
    /// tone of a row are in it, because its countdown changes every minute and is not drawn.
    private struct Look: Equatable {
        let ringPercent: Int?
        let ringTone: LimitTone?
        let dotPercent: Int?
        let dotTone: LimitTone?
        let frame: IconFrame
        let face: FacePicture?
        let badge: SessionBadge
    }

    func show() {
        isShown = true
        update()
    }

    func hide() {
        isShown = false
        given = nil
        // nil is the icon of the bundle.
        NSApp.applicationIconImage = nil
    }

    /// New numbers or another environment in the ring.
    func update() {
        guard isShown else { return }
        lastRows = rows()
        give()
    }

    /// One step of the way to a face or back. The rows are not read again.
    func redraw() {
        guard isShown else { return }
        let now = ProcessInfo.processInfo.systemUptime
        if faces?.isMoving == true, now - givenAt < Self.step { return }
        givenAt = now
        give()
    }

    private func give() {
        let (ring, dot) = lastRows
        let look = Look(
            ringPercent: ring?.percent, ringTone: ring?.tone, dotPercent: dot?.percent, dotTone: dot?.tone,
            frame: faces?.frame ?? .rings, face: faces?.picture, badge: badge)
        guard look != given else { return }
        given = look
        picturesForCheck += 1
        NSApp.applicationIconImage = StatusIcon.image(
            size: Self.size, ring: ring, dot: dot, frame: look.frame, face: look.face, badge: badge, plate: .dock)
    }
}
