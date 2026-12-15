import AikoKit
import AppKit

/// --try-look <folder>: the window in every state with a chosen item, each one written to the folder
/// as a picture for tools/check-plates.py, which measures that a plate reaches the edge of its place.
/// The window draws itself into the picture, so no permission to record the screen is needed. The
/// Office is made up and nothing is saved. The twin of --try-look on Windows.
@MainActor
enum LookCheck {
    static func run(_ host: TerminalHost, _ folder: String) {
        let offices = OfficeCheckData.make()
        host.changingNothing = true
        host.officeFoldersForCheck = offices
        host.sessions = TerminalSessions.fromJson(nil)
        let environments = Store.environments().environments
        host.model = TerminalWindowModel.opened(host.sessions, environments.map(\.name))
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: 1180, height: 760))

        Task { @MainActor in
            host.closeSettings()
            host.closeOffice()
            _ = host.startForCheck(in: NSTemporaryDirectory())
            await picture(host, folder, "sessions")

            var pages: [(String, SettingsPage)] = [
                ("general", .general), ("terminal", .terminal), ("personality", .personality), ("privacy", .privacy),
            ]
            for (at, environment) in environments.enumerated() {
                pages.append(("environment-\(at + 1)", .environment(environment.configDirectories.first ?? "")))
            }
            for (name, page) in pages {
                host.openSettings(at: page)
                await picture(host, folder, "settings-" + name)
            }
            host.closeSettings()

            host.pickFolderQuickly()
            await picture(host, folder, "folders")
            host.closePalette()

            for place in [OfficePlace(.plan), OfficePlace(.dashboard), OfficePlace(.search), OfficePlace(.deck, deck: OfficeCheckData.deck)] {
                host.openOffice(at: place)
                await picture(host, folder, "office-\(place.page)")
                // A card selected: the other rows go quiet, and the names of their decks with them.
                if place.page == .plan, let plan = host.office?.screen as? PlanScreen, let row = plan.board.rows.first {
                    plan.select(.ofCard(row.key))
                    await picture(host, folder, "office-plan-card")
                }
            }
            if let office = host.office, let store = office.stores.first {
                office.newDeck(store)
                await picture(host, folder, "office-new-deck")
            }
            host.closeOffice()
            offices.forEach { try? FileManager.default.removeItem(atPath: $0) }
            NSApp.terminate(nil)
        }
    }

    private static func picture(_ host: TerminalHost, _ folder: String, _ name: String) async {
        try? await Task.sleep(for: .seconds(0.8))
        guard let view = host.window?.contentView, let drawn = view.bitmapImageRepForCachingDisplay(in: view.bounds) else {
            return Log.write("self test: look FAIL no picture of \(name)")
        }
        view.cacheDisplay(in: view.bounds, to: drawn)
        guard let plain = drawn.converting(to: .sRGB, renderingIntent: .default), let bytes = plain.bitmapData else {
            return Log.write("self test: look FAIL no pixels of \(name)")
        }

        var file = Data("P6 \(plain.pixelsWide) \(plain.pixelsHigh) 255\n".utf8)
        let step = plain.bitsPerPixel / 8
        for y in 0..<plain.pixelsHigh {
            let row = bytes + y * plain.bytesPerRow
            for x in 0..<plain.pixelsWide { file.append(row + x * step, count: 3) }
        }
        let scale = plain.pixelsWide / max(1, Int(view.bounds.width))
        let path = (folder as NSString).appendingPathComponent("\(name)@\(scale)x.ppm")
        let written = FileManager.default.createFile(atPath: path, contents: file)
        Log.write("self test: look \(name) \(written ? "drawn" : "FAIL not written")")
    }
}
