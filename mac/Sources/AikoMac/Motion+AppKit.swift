import AikoKit
import AppKit
import SwiftUI

extension Motion {
    // Three times, and no other (D-609): a press, a change of the screen, a hover. The numbers are
    // tokens (D-618).

    /// A small press-in on anything clickable.
    static let press = Double(Theme.motionPress) / 1000

    /// A change of the screen, of a scale and of the layout: a page that takes the place of
    /// another, a panel or a list that opens, rows that make room, a menu that comes up.
    static let screen = Double(Theme.motionScreen) / 1000

    /// The one hover (D-540) and the choice of a row, and the colour of a limit.
    static let hover = Double(Theme.motionHover) / 1000

    /// The system is asked to show fewer animations: everything lands at its end state at once,
    /// the way Motion.IsOn works on Windows.
    static var reduceMotion: Bool {
        NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
    }

    static func curve(_ bezier: CubicBezier, _ duration: Double) -> Animation {
        .timingCurve(
            bezier.x1, bezier.y1, bezier.x2, bezier.y2,
            duration: or0(duration, reduceMotion: reduceMotion))
    }

    static func timing(_ bezier: CubicBezier) -> CAMediaTimingFunction {
        CAMediaTimingFunction(
            controlPoints: Float(bezier.x1), Float(bezier.y1), Float(bezier.x2), Float(bezier.y2))
    }
}

/// A borderless window is dragged by this part. AppKit moves the window, so there is no mouse maths.
struct WindowDragArea: NSViewRepresentable {
    func makeNSView(context: Context) -> NSView { DragView() }

    func updateNSView(_ view: NSView, context: Context) {}

    private final class DragView: NSView {
        override func mouseDown(with event: NSEvent) {
            window?.performDrag(with: event)
        }
    }
}
