import AppKit

/// Where Aiko's always-on-top windows sit next to the menu bar. The twin of TaskbarOrder.cs, which
/// does the same next to the Windows taskbar.
///
/// A spike measured it (RESEARCH, 2026-09-18): a window below level 25 is pushed out of the menu
/// bar's strip, so under the menu bar there is no going.
@MainActor
enum WindowOrder {
    /// Above every ordinary window and above the menu bar, so the island can touch the bar: at rest
    /// it starts where the bar ends and covers nothing.
    static let onTop = NSWindow.Level.statusBar
}
