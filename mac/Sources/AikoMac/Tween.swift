import AikoKit
import AppKit

/// One short animation, driven by a timer that exists only while something moves (D-161). When the
/// system is asked for fewer animations it lands at the end at once and no timer starts at all.
///
/// SwiftUI animates a view by itself. This is for what is drawn in steps of our own: a face on its way to
/// another one, a head set letter by letter, a landing in frames.
@MainActor
final class Tween {
    /// Near enough to a screen's own rate. A step that lands late simply reads the clock and jumps
    /// to where it should be.
    static let frameTime = 1.0 / 60

    private var timer: Timer?
    private var startedAt = Date()
    private var length = 0.0
    private var curve: CubicBezier?
    private var onStep: ((Double) -> Void)?
    private var onDone: (() -> Void)?

    var isRunning: Bool { timer != nil }

    /// Runs from 0 to 1 over this many seconds. A curve of nil hands over the plain share of the
    /// time, for a motion that eases itself.
    func run(
        _ length: Double,
        _ curve: CubicBezier?,
        step: @escaping (Double) -> Void,
        done: @escaping () -> Void = {}
    ) {
        stop()

        guard !Motion.reduceMotion, length > 0 else {
            step(1)
            done()
            return
        }

        self.length = length
        self.curve = curve
        onStep = step
        onDone = done
        startedAt = Date()
        step(0)

        // A common mode timer: while a menu is open or a bar is dragged AppKit runs the loop in its
        // tracking mode, and a plain timer would stop firing until the mouse is let go.
        let timer = Timer(timeInterval: Tween.frameTime, repeats: true) { [weak self] _ in
            MainActor.assumeIsolated { self?.tick() }
        }
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
    }

    func stop() {
        timer?.invalidate()
        timer = nil
        onStep = nil
        onDone = nil
    }

    private func tick() {
        let share = min(1, Date().timeIntervalSince(startedAt) / length)
        onStep?(curve?.ease(share) ?? share)

        if share >= 1 {
            let done = onDone
            stop()
            done?()
        }
    }
}
