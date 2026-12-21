import AikoKit
import AppKit
import SwiftUI

/// The one sign of the sessions (D-409; Keyline, the count chip): the number of the sessions that wait
/// on a flat square, red when one stopped, else orange when an agent asks, else green. The twin of
/// BadgeDrawing.cs, on its 16 unit grid; this draws in AppKit's coordinates, with y going up.
enum BadgePaint {
    /// The menu bar icon while somebody waits (Keyline, the count chip): the number takes the whole
    /// icon, a flat square in the colour of the most important state, one digit in Background, past 9
    /// «9+». The twin of BadgeDrawing.Fill.
    static func fill(_ size: CGFloat, _ badge: SessionBadge) {
        NSColor(tone(badge)).setFill()
        NSRect(x: 0, y: 0, width: size, height: size).fill()
        let digit = NSAttributedString(string: badge.text, attributes: [
            .font: Theme.monoFont(Theme.textSmall * size / 16, weight: .semibold),
            .foregroundColor: NSColor(Theme.background),
        ])
        let measured = digit.size()
        digit.draw(at: NSPoint(x: (size - measured.width) / 2, y: (size - measured.height) / 2))
    }

    /// The chip in the corner of the Dock icon: a flat square in the colour of the most important
    /// state with the number in Background (Keyline, the count chip). The twin of
    /// BadgeDrawing.DrawInCorner.
    static func draw(_ size: CGFloat, _ badge: SessionBadge) {
        guard let shape = shape(size, badge) else { return }
        NSColor(tone(badge)).setFill()
        shape.fill()
        let number = numberText(badge, size)
        let box = shape.bounds
        let measured = number.size()
        number.draw(at: NSPoint(x: box.midX - measured.width / 2, y: box.midY - measured.height / 2))
    }

    /// Everything of the icon but the sign and a gap of one unit around it. Nil when there is no sign.
    static func cutUnder(_ size: CGFloat, _ badge: SessionBadge) -> NSBezierPath? {
        guard let wider = shape(size, badge, grow: size / 16) else { return nil }
        let cut = NSBezierPath(rect: NSRect(x: 0, y: 0, width: size, height: size))
        cut.append(wider)
        cut.windingRule = .evenOdd
        return cut
    }

    /// The colour of the most important state that waits.
    private static func tone(_ badge: SessionBadge) -> Color {
        switch badge.kind {
        case .stopped: Theme.destructive
        case .waiting: Theme.caution
        default: Theme.positive
        }
    }

    /// A flat square around the number, wider for «9+»; grow widens it on every side.
    private static func shape(_ size: CGFloat, _ badge: SessionBadge, grow: CGFloat = 0) -> NSBezierPath? {
        guard badge.kind != .none else { return nil }
        let scale = size / 16
        let height = 9 * scale
        let width = max(height, numberText(badge, size).size().width + 3 * scale)
        return NSBezierPath(rect: NSRect(x: size - width, y: size - height, width: width, height: height).insetBy(dx: -grow, dy: -grow))
    }

    /// A narrow bold face reads at seven pixels; the mono font of the app does not.
    private static func numberText(_ badge: SessionBadge, _ size: CGFloat) -> NSAttributedString {
        NSAttributedString(string: badge.text, attributes: [
            .font: NSFont.systemFont(ofSize: 7.5 * size / 16, weight: .bold),
            .foregroundColor: NSColor(Theme.background),
        ])
    }
}
