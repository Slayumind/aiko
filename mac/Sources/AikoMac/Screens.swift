import AikoKit
import AppKit

/// AppKit counts screen points from the bottom left of the first screen; the core counts from the
/// top left, as Windows does. The turn happens here and nowhere else, so the rule of where the window
/// stands is the same on both systems.
@MainActor
enum Screens {
    /// The top of AppKit's own coordinates: the top of the screen that holds the menu bar.
    private static var top: CGFloat {
        NSScreen.screens.first?.frame.maxY ?? 0
    }

    static func area(_ rect: NSRect) -> ScreenArea {
        ScreenArea(left: rect.minX, top: top - rect.maxY, width: rect.width, height: rect.height)
    }

    static func rect(_ place: WindowPlace) -> NSRect {
        NSRect(x: place.left, y: top - place.top - place.height, width: place.width, height: place.height)
    }
}
