import AikoKit
import AppKit

/// The face of Aiko as an icon (D-673), in the menu bar and in the Dock. No ground comes with it: the
/// black line around the head holds it on a dark and on a light one. The twin of FaceIcon.cs on Windows.
enum StatusIcon {
    /// The icon in the menu bar. The corner is too tight there for a chip: while somebody waits the number
    /// takes the place of the face (Keyline, the count chip).
    static func menuBar(size: CGFloat, _ blend: FaceBlend, badge: SessionBadge = .none) -> NSImage {
        image(size) { box in
            if badge.fillsIcon {
                BadgePaint.fill(size, badge)
            } else {
                face(blend, in: box) { FaceArt.draw($0, points: size) }
            }
        }
    }

    /// The icon in the Dock, in the square of the icon of the app, with the chip over the corner of the
    /// face, as on the taskbar button of Windows.
    static func dock(size: CGFloat, _ blend: FaceBlend, badge: SessionBadge = .none) -> NSImage {
        image(size) { box in
            face(blend, in: box) { FaceArt.icon($0, points: size) }
            BadgePaint.corner(of: box, badge)
        }
    }

    private static func face(_ blend: FaceBlend, in box: NSRect, _ picture: (AikoFace) -> FacePicture) {
        FacePaint.upwards(in: box) { FacePaint.draw(blend, in: box, picture) }
    }

    private static func image(_ size: CGFloat, _ draw: @escaping (NSRect) -> Void) -> NSImage {
        let image = NSImage(size: NSSize(width: size, height: size), flipped: false) { box in
            draw(box)
            return true
        }

        // The colours are hers, so the menu bar must not repaint the icon in its own black or white.
        image.isTemplate = false
        return image
    }
}
