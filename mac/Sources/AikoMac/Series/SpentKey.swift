import AikoKit
import AppKit

/// Keeps the repeats of the key of a confirmed hold from everybody until it goes up (SpentHold).
/// The watch lives only while the key is down. The twin of SpentKey.cs.
@MainActor
enum SpentKey {
    private static var hold = SpentHold()
    private static var watch: Any?

    private static var keyCode: UInt16? {
        KeyNames.plain.first { $0.value == InputMap.key(.hold) }?.key
    }

    /// A hold was confirmed just now.
    static func confirmed() {
        guard let keyCode else { return }
        confirmed(keyDown: CGEventSource.keyState(.combinedSessionState, key: keyCode))
    }

    /// The same with the state of the key given, for a test.
    static func confirmed(keyDown: Bool) {
        hold.confirm(keyDown: keyDown)
        guard hold.spent, watch == nil else { return }
        watch = NSEvent.addLocalMonitorForEvents(matching: [.keyDown, .keyUp]) { event in
            MainActor.assumeIsolated { takes(event) } ? nil : event
        }
    }

    static func takes(_ event: NSEvent) -> Bool {
        guard event.keyCode == keyCode else { return false }
        var taken = false
        if event.type == .keyUp {
            hold.up()
        } else {
            taken = hold.down(isRepeat: event.isARepeat)
        }

        if !hold.spent, let watch {
            NSEvent.removeMonitor(watch)
            self.watch = nil
        }

        return taken
    }
}
