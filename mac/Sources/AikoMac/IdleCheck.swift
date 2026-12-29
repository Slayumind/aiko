import AikoKit
import AppKit

/// --try-idle: whether the window stays still when nothing changes. Each screen settles, and then the
/// check counts the processor time of this app: a window at rest takes almost none. The last one is a
/// view that draws on every frame, and there the check must see the motion, or it would pass on
/// anything. No agent runs in the window. The twin of --try-idle on Windows.
@MainActor
enum IdleCheck {
    private static let settle = Duration.seconds(2)
    private static let watch = Duration.seconds(5)

    /// More than this share of one processor means that something keeps drawing, as on Windows.
    private static let most = 0.015

    static func run(_ host: TerminalHost) {
        let offices = LookCheck.open(host)
        _ = host.startForCheck(in: NSTemporaryDirectory())
        LookCheck.agents(host)

        Task { @MainActor in
            await still("the sessions", host)
            for place in [OfficePlace(.plan), OfficePlace(.dashboard), OfficePlace(.deck, deck: OfficeCheckData.deck), OfficePlace(.search)] {
                host.openOffice(at: place)
                await still("\(place.page)", host)
            }
            host.closeOffice()
            for page in [SettingsPage.general, .personality, .checklist] {
                host.openSettings(at: page)
                await still("the settings, \(page)", host)
            }
            host.closeSettings()

            let island = IslandWindow()
            island.show(CalmCheck.ringsForCheck, at: .default)
            await still("the island", host)
            island.close()

            let probe = Tween()
            probe.run(60, nil) { _ in host.window?.contentView?.needsDisplay = true }
            let moving = await spent()
            probe.stop()
            check("the check sees a window that moves (\(percent(moving)))", moving > most)
            offices.forEach { try? FileManager.default.removeItem(atPath: $0) }
            NSApp.terminate(nil)
        }
    }

    private static func still(_ name: String, _ host: TerminalHost) async {
        // The caret of a field blinks by itself.
        (host.window?.firstResponder as? NSTextView)?.insertionPointColor = .clear
        let share = await spent()
        check("\(name) at rest (\(percent(share)))", share <= most)
    }

    /// The share of one processor this app takes, once the screen has settled.
    private static func spent() async -> Double {
        try? await Task.sleep(for: settle)
        let (start, before) = (ContinuousClock.now, clock())
        try? await Task.sleep(for: watch)
        return Double(clock() - before) / Double(CLOCKS_PER_SEC) / ((ContinuousClock.now - start) / .seconds(1))
    }

    private static func percent(_ share: Double) -> String { String(format: "%.1f %%", share * 100) }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: idle \(ok ? "ok" : "FAIL") \(what)")
    }
}
