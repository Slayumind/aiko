import AikoKit
import AppKit

/// The picture of Aiko in the Dock while her window is open: the face she has now (D-617, D-673), in the
/// square of the app icon. With the window closed the Dock has the icon file again. The number of waiting
/// sessions is a flat square in the corner, in the colour of the most important state: the badge of macOS
/// is always red, and red means danger here.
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

    /// The face being played, shared with the menu bar icon and the island: Aiko is in one place at
    /// a time.
    var faces: FacePlay?

    /// Who waits for the person (D-409).
    var badge = SessionBadge.none {
        didSet { give() }
    }

    private(set) var isShown = false
    private var given: Look?
    private var givenAt: TimeInterval = 0

    /// How many pictures the Dock was given, for --try-dock.
    private(set) var picturesForCheck = 0

    /// All that the picture is made of: the same look is not given twice.
    private struct Look: Equatable {
        let blend: FaceBlend
        let badge: SessionBadge
    }

    func show() {
        isShown = true
        give()
    }

    func hide() {
        isShown = false
        given = nil
        // nil is the icon of the bundle.
        NSApp.applicationIconImage = nil
    }

    /// One step of the way to another face.
    func redraw() {
        let now = ProcessInfo.processInfo.systemUptime
        if faces?.isMoving == true, now - givenAt < Self.step { return }
        givenAt = now
        give()
    }

    private func give() {
        let look = Look(blend: faces?.blend ?? .whole(.fresh), badge: badge)
        guard isShown, look != given else { return }
        given = look
        picturesForCheck += 1
        NSApp.applicationIconImage = StatusIcon.dock(size: Self.size, look.blend, badge: badge)
    }
}
