import AikoKit
import AppKit
import SwiftUI

/// The question the window asks now, before a delete or a close. It holds the window until it is
/// answered (Keyline, «Danger»): a press beside it, Tab or any other key changes nothing. What still
/// works is the question itself, the pairs that answer it, the buttons of the window and the scroll.
/// The strip of a question and the lines that answer it say where they are with AnswerSpot; the
/// presses are watched only while a question is in sight. The twin of OpenQuestion.cs.
@MainActor
enum OpenQuestion {
    private static let spots = NSHashTable<AnswerSpotView>.weakObjects()
    private static var watch: Any?

    /// The button whose press was kept from the page: it does not hear the same button go up either.
    private static var kept: Int?

    /// The keys of macOS itself: quit, hide and minimize.
    private static let system: Set<String> = ["Cmd+Q", "Cmd+H", "Cmd+M"]

    /// Whether a question of this window waits for its answer.
    static func holds(_ window: NSWindow?) -> Bool {
        guard let window else { return false }
        return spots.allObjects.contains { $0.asks && $0.isInSight(of: window) }
    }

    /// Whether the window may hear a key while a question is open.
    static func passes(_ event: NSEvent) -> Bool {
        guard let name = KeyNames.of(event) else { return false }
        return answers(name) || system.contains(name)
    }

    /// The held key and Esc answer a question.
    static func answers(_ name: String?) -> Bool {
        name == InputMap.key(.hold) || name == InputMap.key(.back)
    }

    static func add(_ spot: AnswerSpotView) {
        spots.add(spot)
        follow()
    }

    /// A question came or went: the presses are watched only between the two.
    static func follow() {
        let asked = spots.allObjects.contains { $0.asks && $0.window != nil }
        if asked, watch == nil {
            watch = NSEvent.addLocalMonitorForEvents(matching: [
                .leftMouseDown, .rightMouseDown, .otherMouseDown, .leftMouseUp, .rightMouseUp, .otherMouseUp,
            ]) { event in
                MainActor.assumeIsolated { takes(event) } ? nil : event
            }
        } else if !asked, kept == nil, let watch {
            NSEvent.removeMonitor(watch)
            self.watch = nil
        }
    }

    static func takes(_ event: NSEvent) -> Bool {
        switch event.type {
        case .leftMouseUp, .rightMouseUp, .otherMouseUp:
            guard kept == event.buttonNumber else { return false }
            kept = nil
            follow()
            return true
        default:
            kept = nil
            guard let window = event.window, holds(window), !reaches(event.locationInWindow, in: window) else { return false }
            if event.type == .leftMouseDown, event.locationInWindow.y >= window.contentLayoutRect.maxY {
                // The title bar still moves the window; its other parts wait. The system takes the
                // button until it goes up.
                window.performDrag(with: event)
                return true
            }
            kept = event.buttonNumber
            show(in: window)
            return true
        }
    }

    /// A question scrolled away comes back, so the window does not look frozen.
    static func show(in window: NSWindow?) {
        guard let window, let asked = spots.allObjects.last(where: { $0.asks && $0.isInSight(of: window) }) else { return }
        asked.scrollToVisible(asked.bounds)
    }

    /// Whether a press lands on the question, on a part that answers it, on a button of the window or on
    /// a scroll bar.
    private static func reaches(_ point: NSPoint, in window: NSWindow) -> Bool {
        if spots.allObjects.contains(where: { $0.answers && $0.isInSight(of: window) && $0.bounds.contains($0.convert(point, from: nil)) }) {
            return true
        }
        let buttons = [NSWindow.ButtonType.closeButton, .miniaturizeButton, .zoomButton].compactMap { window.standardWindowButton($0) }
        if buttons.contains(where: { $0.bounds.contains($0.convert(point, from: nil)) }) { return true }
        guard let content = window.contentView else { return false }
        return content.hitTest(content.superview?.convert(point, from: nil) ?? point) is NSScroller
    }
}

/// Says where a question or its answers stand in the window. It lies behind the part and takes no press.
///
///     HoldStrip(...).background(AnswerSpot(asks: true))
///     KeysLine(...).background(AnswerSpot())
struct AnswerSpot: NSViewRepresentable {
    /// The part is a question and holds the window while it is in sight.
    var asks = false
    /// A press on the part still works while a question is open.
    var answers = true

    func makeNSView(context: Context) -> AnswerSpotView {
        let view = AnswerSpotView()
        view.asks = asks
        view.answers = answers
        OpenQuestion.add(view)
        return view
    }

    func updateNSView(_ view: AnswerSpotView, context: Context) {
        view.answers = answers
        guard view.asks != asks else { return }
        view.asks = asks
        OpenQuestion.follow()
    }

    static func dismantleNSView(_ view: AnswerSpotView, coordinator: ()) {
        view.asks = false
        OpenQuestion.follow()
    }
}

final class AnswerSpotView: NSView {
    var asks = false
    var answers = true

    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        OpenQuestion.follow()
    }

    /// A question in a hidden part or in a panel folded to nothing asks nobody. One scrolled away
    /// still asks: its keys work, and the next press brings it back.
    func isInSight(of window: NSWindow) -> Bool {
        self.window === window && !isHiddenOrHasHiddenAncestor
            && sequence(first: self as NSView, next: \.superview).allSatisfy { !$0.bounds.isEmpty }
    }
}
