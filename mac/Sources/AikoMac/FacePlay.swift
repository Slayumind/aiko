import AikoKit
import AppKit

/// The way from one face of Aiko to another (D-211, D-673): one fade, which turns around from where it is
/// when a face is called back halfway.
///
/// The twin of FaceView.cs and TrayFaceAnimator.cs at once. Windows hands the tray a picture and so plays
/// eight pictures; macOS draws the menu bar icon itself, so every place gets the same smooth fade, and one
/// player serves whichever one is on screen.
@MainActor
final class FacePlay {
    private let tween = Tween()

    /// The face as it stands right now.
    private(set) var blend = FaceBlend.whole(.fresh)

    /// On the way to another face. The step that ends the way is called with this off.
    private(set) var isMoving = false

    /// Called on every step. Whoever is on screen redraws.
    var changed: (() -> Void)?

    func show(_ face: AikoFace) {
        guard face != blend.to else { return }

        let start = blend.toward(face)
        isMoving = true
        tween.run(Motion.screen, nil) { [weak self] share in
            self?.blend = TrayFaceMotion.at(start, share)
            self?.changed?()
        } done: { [weak self] in
            self?.isMoving = false
            self?.blend = .whole(face)
            self?.changed?()
        }
    }
}
