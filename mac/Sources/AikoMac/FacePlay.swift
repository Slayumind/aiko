import AikoKit
import AppKit

/// The way to a face and back (D-211): the face fades in over the rings, stays, and fades out. A
/// face called back halfway turns around from where it is.
///
/// The twin of IslandFaceAnimator.cs and TrayFaceAnimator.cs at once. Windows hands the tray a
/// picture and so plays eight pictures; macOS draws the menu bar icon itself, so both surfaces get
/// the same smooth fade, and one player serves whichever one is on screen.
@MainActor
final class FacePlay {
    private let tween = Tween()

    /// How the rings and the face stand right now.
    private(set) var frame = IconFrame.rings

    private(set) var picture: FacePicture?

    /// On the way to a face or back. The step that ends the way is called with this off.
    private(set) var isMoving = false

    /// Called on every step. Whoever is on screen redraws.
    var changed: (() -> Void)?

    func show(_ picture: FacePicture) {
        self.picture = picture
        play(to: .wholeFace)
    }

    func hide() {
        guard picture != nil else { return }
        play(to: .rings)
    }

    /// A new face over a face takes its place at once.
    private func play(to end: IconFrame) {
        tween.stop()
        let start = frame
        guard start != end else {
            finish()
            return
        }

        isMoving = true
        tween.run(Motion.screen, nil) { [weak self] share in
            guard let self else { return }
            self.frame = TrayFaceMotion.at(start, end, share)
            self.changed?()
        } done: { [weak self] in
            self?.finish()
        }
    }

    private func finish() {
        isMoving = false
        // Nothing keeps a face that is not on screen: the next one comes with its own picture.
        if !frame.showsFace {
            picture = nil
        }
        changed?()
    }
}
