import AikoKit
import AppKit
import SwiftUI

/// The one sign of the sessions (D-409; Keyline, the count chip): the number of the sessions that wait
/// on a flat square, red when one stopped, else orange when an agent asks, else green. The twin of
/// BadgeDrawing.cs, on its 16 unit grid; this draws in AppKit's coordinates, with y going up.
enum BadgePaint {
    /// The menu bar icon while somebody waits (Keyline, the count chip): the number takes the whole
    /// icon, in the mono face of the app. The twin of BadgeDrawing.Fill.
    static func fill(_ size: CGFloat, _ badge: SessionBadge) {
        draw(badge, in: NSRect(x: 0, y: 0, width: size, height: size),
             font: Theme.monoFont(Theme.textSmall * size / 16, weight: .semibold))
    }

    /// The chip over the upper right corner of a picture, half as wide as the picture: the Dock icon
    /// has it where the taskbar button of Windows has its overlay. The twin of BadgeDrawing.Render.
    static func corner(of picture: NSRect, _ badge: SessionBadge) {
        guard badge.kind != .none else { return }
        let side = picture.width / 2
        draw(badge, in: NSRect(x: picture.maxX - side, y: picture.maxY - side, width: side, height: side),
             font: NSFont.systemFont(ofSize: 10 * side / 16, weight: .bold))
    }

    /// A flat square in the colour of the most important state, with the number in Background, past 9
    /// «9+».
    private static func draw(_ badge: SessionBadge, in box: NSRect, font: NSFont) {
        NSColor(tone(badge)).setFill()
        box.fill()
        let number = NSAttributedString(string: badge.text, attributes: [
            .font: font, .foregroundColor: Theme.nsBackground,
        ])
        let measured = number.size()
        number.draw(at: NSPoint(x: box.midX - (measured.width / 2), y: box.midY - (measured.height / 2)))
    }

    /// The colour of the most important state that waits.
    private static func tone(_ badge: SessionBadge) -> Color {
        switch badge.kind {
        case .stopped: Theme.destructive
        case .waiting: Theme.caution
        default: Theme.positive
        }
    }
}
