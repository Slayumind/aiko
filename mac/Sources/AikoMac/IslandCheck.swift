import AikoKit
import AppKit

/// The self test doors of the island: they drive it from code and write down what happened, for a
/// machine nobody is looking at. The twin of Island/IslandCheck.cs, which does the same on Windows
/// with --try-island and its friends.
///
/// Nothing here touches the person's mouse and nothing is saved. Every door quits when it is done.
@MainActor
enum IslandCheck {
    static func run(_ what: String, shell: AikoShell) {
        Log.write("self test: \(what), fewer animations: \(Motion.reduceMotion), "
            + "a full screen window in front: \(FullScreenWatch.isFullScreenInFront())")

        switch what {
        case "drag":
            drag(shell.islandForCheck())
        case "slot":
            slot(shell.islandForCheck())
        case "face":
            face(shell, shell.islandForCheck())
        case "face-icon":
            faceOnTheIcon(shell)
        case "hold":
            // The island as it stands, for a snapshot: AIKO_TRY_SESSIONS gives it marks, and
            // AIKO_TRY_SECONDS how long it stays.
            let island = shell.islandForCheck()
            Log.write("self test: island \(size(island)) at \(place(island))")
            quit(after: Double(ProcessInfo.processInfo.environment["AIKO_TRY_SECONDS"] ?? "") ?? 8)
        default:
            Log.write("self test: there is no check called \(what)")
            quit(after: 0.2)
        }
    }

    /// Holds the slot of the landing on screen so a person, or a screenshot from another computer, can
    /// look at it. The twin of --try-slot on Windows. AIKO_TRY_SECONDS sets how long, and
    /// AIKO_TRY_EDGE which edge: top, bottom, left, right.
    private static func slot(_ island: IslandWindow) {
        let seconds = Double(ProcessInfo.processInfo.environment["AIKO_TRY_SECONDS"] ?? "") ?? 3
        let edge: ScreenEdge = switch ProcessInfo.processInfo.environment["AIKO_TRY_EDGE"] {
        case "bottom": .bottom
        case "left": .left
        case "right": .right
        default: .top
        }

        // The island is put away while the slot is held: the two sit in the same place, and the
        // point of this door is to look at the slot.
        island.hide(true)
        island.showSlotForCheck(on: edge)
        Log.write("self test: slot held on the \(edge) edge for \(seconds) s")

        after(seconds) {
            island.hideSlotForCheck()
            island.hide(false)
            Log.write("self test: slot gone")
            quit(after: 0.3)
        }
    }

    /// The island is taken from the top of the screen to the left edge, the way a person would
    /// drag it, and what it does on the way is written down: the shape in hand, the slot,
    /// and where it ends up.
    private static func drag(_ island: IslandWindow) {
        let from = Screens.point(NSPoint(x: island.frame.midX, y: island.frame.midY))
        let work = Screens.work(over: from)
        let to = Point(work.x + 30, work.y + (work.height / 3))

        island.press(at: from)

        let steps = 30
        for step in 1...steps {
            after(0.015 * Double(step)) {
                let share = Double(step) / Double(steps)
                island.hold(at: Point(
                    from.x + ((to.x - from.x) * share),
                    from.y + ((to.y - from.y) * share)))
            }
        }

        after(0.6) {
            let slot = island.landingSlot
            Log.write("self test: in hand \(size(island)) at \(place(island)), "
                + "slot \(slot.map { "\(Int($0.width))x\(Int($0.height)) at \(Int($0.minX)),\(Int($0.minY))" } ?? "missing")")
            island.letGo()
        }

        after(1.5) {
            let landed = Screens.box(island.frame)
            Log.write("self test: landed \(size(island)) at \(place(island)) on the \(island.edge) edge, "
                + "left edge of the work area: \(Int(work.x)), island left: \(Int(landed.x)), "
                + "slot gone: \(island.landingSlot == nil)")
            quit(after: 0.2)
        }
    }

    /// Another face comes to the island and the calm one comes back, and the island keeps its size.
    private static func face(_ shell: AikoShell, _ island: IslandWindow) {
        let sampler = Sampler(island)
        let before = size(island)

        shell.showFaceForCheck(.working)

        after(0.8) {
            shell.showFaceForCheck(.fresh)
        }

        after(1.6) {
            sampler.stop()
            let sizes = sampler.takeSizes()
            Log.write("self test: the island is \(before), its size stays with every face: \(sizes.allSatisfy { $0 == before }) "
                + "in \(sizes.count) looks")
            quit(after: 0.2)
        }
    }

    /// The same face on the menu bar icon, where there is no window to measure: the picture itself
    /// is counted instead. Windows hands the tray eight pictures per step; this one has to draw
    /// many more than that, because it is smooth.
    private static func faceOnTheIcon(_ shell: AikoShell) {
        // The pictures themselves, not their hashes: Foundation hashes only a part of a large
        // value, and two icons a frame apart differ in very few bytes.
        var pictures: [Data] = []
        let timer = Timer(timeInterval: 0.02, repeats: true) { _ in
            MainActor.assumeIsolated {
                if let picture = shell.iconPictureForCheck {
                    pictures.append(picture)
                }
            }
        }

        RunLoop.main.add(timer, forMode: .common)
        shell.showFaceForCheck(.working)

        after(0.8) {
            Log.write("self test: face on the icon, \(Set(pictures).count) different pictures "
                + "in \(pictures.count) looks")
            pictures = []
            shell.showFaceForCheck(.fresh)
        }

        after(1.8) {
            timer.invalidate()
            Log.write("self test: the calm face is back, \(Set(pictures).count) different pictures "
                + "in \(pictures.count) looks")
            quit(after: 0.2)
        }
    }

    /// Writes down the size of the island every 30 ms, so a check can say what it did on the way
    /// and not only where it ended up.
    @MainActor
    private final class Sampler {
        private let island: IslandWindow
        private var sizes: [String] = []
        private var timer: Timer?

        init(_ island: IslandWindow) {
            self.island = island
            let timer = Timer(timeInterval: 0.03, repeats: true) { [weak self] _ in
                MainActor.assumeIsolated { self?.take() }
            }

            RunLoop.main.add(timer, forMode: .common)
            self.timer = timer
        }

        func stop() {
            timer?.invalidate()
            timer = nil
        }

        /// What has been seen so far, and then start again.
        func takeSizes() -> [String] {
            defer { sizes = [] }
            return sizes
        }

        private func take() {
            sizes.append(IslandCheck.size(island))
        }
    }

    fileprivate static func size(_ island: IslandWindow) -> String {
        "\(Int(island.frame.width))x\(Int(island.frame.height))"
    }

    private static func place(_ island: IslandWindow) -> String {
        let box = Screens.box(island.frame)
        return "\(Int(box.x)),\(Int(box.y))"
    }

    private static func after(_ seconds: Double, _ step: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds) { step() }
    }

    private static func quit(after seconds: Double) {
        after(seconds) { NSApp.terminate(nil) }
    }
}
