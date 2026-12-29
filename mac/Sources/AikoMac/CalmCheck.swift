import AikoKit
import AppKit

/// --try-calm: with motion off every action shows the end of its change at once. After each action the
/// window draws itself twice, at its first change and when any motion would be over, and the two pictures are the
/// same to the pixel. The same actions go first with motion on, and there most of the pairs must differ:
/// a check that sees no motion would pass on anything. The Office is made up and nothing is saved. The
/// twin of --try-calm on Windows.
@MainActor
enum CalmCheck {
    /// Longer than the longest motion of a screen, and the hover after it.
    private static let over = Duration.milliseconds(600)

    private static let frame = Duration.milliseconds(17)

    private struct Step {
        let name: String
        /// Where the change is seen, when it is not the window.
        var on: NSView?
        let act: @MainActor () -> Void
    }

    static func run(_ host: TerminalHost) {
        let offices = OfficeCheckData.make()
        host.changingNothing = true
        host.officeFoldersForCheck = offices
        host.sessions = TerminalSessions.fromJson(nil)
        host.model = TerminalWindowModel.opened(host.sessions, Store.environments().environments.map(\.name))
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: 1180, height: 760))

        Task { @MainActor in
            if Motion.reduceMotion {
                Log.write("self test: calm skipped the actions with motion, the system shows fewer animations")
            } else {
                let walked = await walk(host)
                let still = walked.filter { $0.pixels == 0 }.map(\.name)
                check("with motion the check sees \(walked.count - still.count) of \(walked.count) actions move", still.count < walked.count / 2)
                Log.write("self test: calm at once with motion too: " + still.joined(separator: ", "))
            }

            Motion.offForCheck = true
            for step in await walk(host) {
                check("without motion it stands at once: \(step.name) (\(step.pixels) pixels differ)", step.pixels == 0)
            }
            offices.forEach { try? FileManager.default.removeItem(atPath: $0) }
            NSApp.terminate(nil)
        }
    }

    /// All the actions one after another, and how many pixels changed after each when it was done.
    private static func walk(_ host: TerminalHost) async -> [(name: String, pixels: Int)] {
        host.closeSettings()
        host.openOffice(at: OfficePlace(.plan))
        try? await Task.sleep(for: over)
        let island = IslandWindow()
        island.show(ringsForCheck, at: .default)
        defer { island.close() }
        var result: [(name: String, pixels: Int)] = []
        for step in steps(host) + steps(island) {
            guard let view = step.on ?? host.window?.contentView else { continue }
            let before = pixels(view)
            step.act()
            let first = await firstChange(view, from: before)
            try? await Task.sleep(for: over)
            let last = pixels(view)
            result.append((step.name, different(first, last)))
        }
        return result
    }

    /// The picture one frame after the first change. The change itself may come some frames later on a busy
    /// Mac, and that is no motion: a check that took the first frame failed beside a build.
    private static func firstChange(_ view: NSView, from before: [Data]) async -> [Data] {
        let start = ContinuousClock.now
        repeat {
            try? await Task.sleep(for: frame)
        } while pixels(view) == before && ContinuousClock.now - start < over
        // Esc closes a panel in the next turn of the main queue, after the drawing.
        try? await Task.sleep(for: frame)
        return pixels(view)
    }

    /// The screens of the Office by their keys, as a person walks them, then the column and the settings.
    private static func steps(_ host: TerminalHost) -> [Step] {
        func key(_ name: String, _ action: InputAction) -> Step {
            Step(name: name) { OfficeCheck.press(InputMap.key(action), host) }
        }
        func go(_ name: String, _ place: OfficePlace) -> Step { Step(name: name) { host.openOffice(at: place) } }
        func open(_ name: String, _ page: SettingsPage) -> Step { Step(name: name) { host.openSettings(at: page) } }
        return [
            Step(name: "a card is selected on the Plan") { OfficeCheck.press("↓", host) },
            Step(name: "the next card") { OfficeCheck.press("↓", host) },
            key("the card asks before a delete", .delete),
            key("the question goes away", .back),
            key("the selection is cleared", .back),
            key("the Plan by months", .switchView),
            Step(name: "a release is selected") { OfficeCheck.press("↓", host) },
            key("the release opens whole", .open),
            key("the screen goes back", .back),
            go("the dashboard", OfficePlace(.dashboard)),
            Step(name: "a card is selected on the dashboard") { OfficeCheck.press("↓", host) },
            key("the dashboard with nothing selected", .back),
            key("the dashboard by quarters", .switchView),
            key("the spend", .spendView),
            key("the done work again", .spendView),
            go("a deck", OfficePlace(.deck, deck: OfficeCheckData.deck)),
            Step(name: "a card is selected on the deck") { OfficeCheck.press("↓", host) },
            key("the deck with nothing selected", .back),
            key("the deck by months", .switchView),
            go("the search", OfficePlace(.search)),
            Step(name: "the left column folds away") { host.toggleColumn() },
            Step(name: "the left column comes back") { host.toggleColumn() },
            open("the page of the personality", .personality),
            open("the page of the window", .terminal),
            open("the page of the privacy", .privacy),
            open("the page of the first settings", .general),
            Step(name: "the first run") { host.openSettings(at: .checklist, item: .access).firstRun = true },
            Step(name: "the next step of the first run") { OfficeCheck.press("↓", host) },
            Step(name: "the last page of the first run") { host.openSettings(at: .checklist).checklist?.showDoneForCheck() },
        ]
    }

    private static func steps(_ island: IslandWindow) -> [Step] {
        let view = island.viewForCheck
        return [
            Step(name: "the island opens", on: view) { island.unfold(true) },
            Step(name: "the island closes", on: view) { island.unfold(false) },
        ]
    }

    /// Made-up numbers of two environments, for the rings of the island.
    private static var ringsForCheck: [CardState] {
        let now = Date()
        return [("Main", 31), ("Work", 93)].map { name, percent in
            let window = LimitWindow(kind: .fiveHour, percent: percent, resetsAt: now.addingTimeInterval(7800))
            return .from(LimitSnapshot(environment: name, source: .statusLine, receivedAt: now, windows: [window]), now)
        }
    }

    /// The view drawn by itself, one piece of data for a row of pixels. The caret of a field blinks by itself, with
    /// motion and without, so it is not drawn.
    private static func pixels(_ view: NSView) -> [Data] {
        (view.window?.firstResponder as? NSTextView)?.insertionPointColor = .clear
        guard let drawn = view.bitmapImageRepForCachingDisplay(in: view.bounds) else { return [] }
        view.cacheDisplay(in: view.bounds, to: drawn)
        guard let bytes = drawn.bitmapData, drawn.bitsPerPixel == 32 else { return [] }
        return (0..<drawn.pixelsHigh).map { Data(bytes: bytes + $0 * drawn.bytesPerRow, count: drawn.pixelsWide * 4) }
    }

    /// How many pixels differ. Whole rows are compared first: most of them are the same, and pixel by
    /// pixel the check took minutes. A picture that could not be drawn differs from everything.
    private static func different(_ first: [Data], _ last: [Data]) -> Int {
        guard !first.isEmpty, first.count == last.count else { return max(first.count, last.count, 1) }
        return zip(first, last).filter { $0 != $1 }.reduce(0) { sum, rows in
            sum + stride(from: 0, to: min(rows.0.count, rows.1.count), by: 4).filter { rows.0[$0..<$0 + 4] != rows.1[$0..<$0 + 4] }.count
        }
    }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: calm \(ok ? "ok" : "FAIL") \(what)")
    }
}
