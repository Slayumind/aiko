import AikoKit
import AppKit
import SwiftUI

/// --try-look <folder>: the window in every state with a chosen item, each one written to the folder
/// as a picture for tools/check-plates.py, which measures that a plate reaches the edge of its place.
/// The window draws itself into the picture, so no permission to record the screen is needed. The
/// Office is made up and nothing is saved. The twin of --try-look on Windows.
///
/// AIKO_TRY_VIEW=rest draws the other screens instead, for a look by eye: the questions of the list, the
/// rest of the Office and the steps of the first run. AIKO_TRY_WIDTH gives the window another width.
/// AIKO_TRY_HOVER=1 draws everything that answers the mouse as if the mouse were on it, and
/// AIKO_TRY_FOCUS=1 every focus ring: one picture shows all of a screen, and the mouse of the person
/// stays free.
@MainActor
enum LookCheck {
    /// What AIKO_TRY_HOVER and AIKO_TRY_FOCUS ask for. Both are off outside this check.
    private(set) static var everythingHovered = false
    private(set) static var everythingFocused = false

    static func run(_ host: TerminalHost, _ folder: String) {
        let asked = ProcessInfo.processInfo.environment
        everythingHovered = asked["AIKO_TRY_HOVER"] == "1"
        everythingFocused = asked["AIKO_TRY_FOCUS"] == "1"
        let offices = open(host, width: asked["AIKO_TRY_WIDTH"].flatMap(Double.init) ?? 1180)
        let environments = Store.environments().environments

        Task { @MainActor in
            host.closeSettings()
            host.closeOffice()
            if asked["AIKO_TRY_VIEW"] == "rest" {
                await rest(host, folder)
                offices.forEach { try? FileManager.default.removeItem(atPath: $0) }
                NSApp.terminate(nil)
                return
            }
            _ = host.startForCheck(in: NSTemporaryDirectory())
            await picture(host, folder, "sessions")
            agents(host)
            await picture(host, folder, "agents")
            frame(host)
            await picture(host, folder, "frame")
            // The release is gone: its gap in the line closes.
            host.state.officeLine = nil
            await picture(host, folder, "frame-alone")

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

    /// The window with an Office that is made up and no sessions, saving nothing. Gives back the folders
    /// of the Office, for the check to remove at its end.
    static func open(_ host: TerminalHost, width: Double = 1180) -> [String] {
        let offices = OfficeCheckData.make()
        host.changingNothing = true
        host.officeFoldersForCheck = offices
        host.sessions = TerminalSessions.fromJson(nil)
        host.model = TerminalWindowModel.opened(host.sessions, Store.environments().environments.map(\.name))
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: width, height: 760))
        host.followWidth()
        return offices
    }

    private static func rest(_ host: TerminalHost, _ folder: String) async {
        await picture(host, folder, "empty")
        voice(folder)
        heads()
        tops()
        write(SmallLook(), folder, "small")
        _ = host.startForCheck(in: NSTemporaryDirectory())
        agents(host)
        host.askClose()
        host.state.closeHold.showForCheck(0.4)
        await picture(host, folder, "closing")
        OfficeCheck.press("Esc", host)
        host.startRename(host.model.sessionId)
        await picture(host, folder, "renaming")
        OfficeCheck.press("Esc", host)
        host.toggleColumn()
        await picture(host, folder, "folded")
        host.toggleColumn()
        host.askToStop(.quit) { _ in }
        await picture(host, folder, "quit")
        OfficeCheck.press("Esc", host)

        // A new name opened the column of a narrow window, and there it is folded by itself.
        if host.narrow, !host.columnFolded { host.toggleColumn() }
        for what in ["month", "column", "whole", "release", "decision", "months", "adding", "quarter", "day", "spend", "search", "archive"] {
            host.closeOffice()
            await OfficeCheck.show(host, what, deck: OfficeCheckData.deck)
            await picture(host, folder, "office-" + what)
        }
        host.closeOffice()

        for item in ChecklistLayout.order {
            host.openSettings(at: .checklist, item: item).firstRun = true
            // The head of a step is set letter by letter.
            try? await Task.sleep(for: .seconds(0.6))
            await picture(host, folder, "first-run-\(item)")
        }
        host.openSettings(at: .checklist).checklist?.showDoneForCheck()
        try? await Task.sleep(for: .seconds(0.6))
        await picture(host, folder, "first-run-done")
        host.closeSettings()
    }

    /// Sessions of both agents in every state, with the plus open into the signs of the agents. The open
    /// session stays the command line, so no agent starts.
    static func agents(_ host: TerminalHost) {
        guard let open = host.model.session(host.sessions) else { return }
        let rows: [(String, String, TerminalActivity, TerminalEvent?)] = [
            ("Sort the seeds by month", "claude", .working, TerminalEvent(kind: .editing, detail: "seeds.json", at: 0)),
            ("Draw the plan of a bed", "codex", .working, TerminalEvent(kind: .running, detail: "npm test", at: 0)),
            ("Clean the old notes", "claude", .waiting, TerminalEvent(kind: .asksPermission, detail: "git push", at: 0)),
            ("Write the first screen", "codex", .waiting, TerminalEvent(kind: .asksQuestion, detail: "", at: 0)),
            ("Name the garden", "claude", .done, nil),
            ("Check the water table", "codex", .exited, nil),
        ]
        for (at, row) in rows.enumerated() {
            let id = "look-\(at)"
            host.sessions = host.sessions.add(
                id: id, environment: open.environment, folder: "/work/garden-planner", name: row.0, now: open.lastUsed, kind: .agent, agent: row.1)
            host.liveForCheck[id] = LiveTerminal(activity: row.2, line: row.3.map(TerminalHost.eventLine) ?? "")
        }
        host.state.plusOpenForCheck = true
        host.draw()
        // After the drawing: it takes the agents of the environment, and here there may be only one.
        host.state.agentChoices = [AgentCatalog.claude] + AgentCatalog.all.filter { $0.id != AgentCatalog.claudeId }
    }

    /// The top line of the terminal of an agent that works on a release: the name of the session, the agent
    /// and the release beside it. The names are long, so a narrow window shows what is cut. Only the state
    /// is set: no program of the agent starts.
    private static func frame(_ host: TerminalHost) {
        host.state.chosen = "look-1"
        host.state.program = AgentCatalog.find("codex")?.program ?? ""
        host.state.officeLine = (SessionLine(OfficeCheckData.deck, 1, nil, "Garden Planner App for spring", 2, 5), nil)
    }

    /// The words of Aiko in a terminal with no program: leaned, though the font of the window has no
    /// italics (LeaningFontManager).
    private static func voice(_ folder: String) {
        let terminal = AikoTerminalView(frame: NSRect(x: 0, y: 0, width: 480, height: 120))
        terminal.font = TerminalHost.terminalFont()
        terminal.nativeForegroundColor = Theme.nsInk
        terminal.nativeBackgroundColor = Theme.nsBackground
        terminal.feed(text: "● \u{1B}[3m(^_^) Leaned words, наклонные слова\u{1B}[23m\r\n\r\n  Upright words, прямые слова\r\n")
        write(terminal, folder, "voice")
        let italic = NSFontManager.shared.convert(terminal.font, toHaveTrait: .italicFontMask)
        let leans = CTFontGetMatrix(italic).c > 0 || NSFontManager.shared.traits(of: italic).contains(.italicFontMask)
        Log.write("self test: look \(leans ? "ok" : "FAIL") the italics of a terminal lean")
    }

    /// The capitals of a head end on the baseline at every size of the product: Head.belowBaseline from
    /// the bottom, within a point. The twin of HeadBaselineTests on Windows. Д, Щ, Ц and Q have a tail
    /// under the line, so the words have none of them.
    private static func heads() {
        let room: CGFloat = 40
        for (width, small) in [(1000, true), (1000, false), (748, false), (320, false)] as [(CGFloat, Bool)] {
            let size = Head.size(forWindow: width, small: small)
            let view = NSHostingView(rootView: Head(text: "НЕНЕ HEAD", small: small, windowWidth: width).padding(room).background(Theme.background))
            view.frame = NSRect(origin: .zero, size: view.fittingSize)
            guard let drawn = view.bitmapImageRepForCachingDisplay(in: view.bounds) else {
                Log.write("self test: look FAIL no picture of a head of \(Int(size))")
                continue
            }
            view.cacheDisplay(in: view.bounds, to: drawn)
            let scale = CGFloat(drawn.pixelsHigh) / view.bounds.height
            let inked = (0..<drawn.pixelsHigh).filter { y in
                (0..<drawn.pixelsWide).contains { (drawn.colorAt(x: $0, y: y)?.brightnessComponent ?? 0) > 0.5 }
            }
            let height = view.bounds.height - 2 * room
            let baseline = height - Head.belowBaseline(size)
            let top = inked.first.map { CGFloat($0) / scale - room } ?? -1
            let bottom = inked.last.map { CGFloat($0 + 1) / scale - room } ?? -1
            let stands = abs(bottom - baseline) <= 1 && top >= 0 && bottom <= height
            Log.write("self test: look \(stands ? "ok" : "FAIL") a head of \(Int(size)) ends at \(bottom), its baseline is at \(baseline)")
        }
    }

    /// The two choices of a stage stay together: at the right edge of the line of the words, or under it,
    /// one under the other from the left edge. The twin of StageTopTests on Windows.
    private static func tops() {
        for (width, together) in [(224, false), (440, true)] as [(CGFloat, Bool)] {
            let view = NSHostingView(rootView: StageTop {
                Theme.ink.frame(width: 100, height: 10).stageTop(.grow)
                Flow.choices {
                    Theme.ink.frame(width: 115, height: 10)
                    Theme.ink.frame(width: 115, height: 10)
                }
            }.frame(width: width, alignment: .leading).background(Theme.background))
            view.frame = NSRect(origin: .zero, size: view.fittingSize)
            guard let drawn = view.bitmapImageRepForCachingDisplay(in: view.bounds) else {
                Log.write("self test: look FAIL no picture of the choices at \(Int(width))")
                continue
            }
            view.cacheDisplay(in: view.bounds, to: drawn)
            let scale = CGFloat(drawn.pixelsWide) / view.bounds.width
            let lit = { (x: CGFloat, y: Int) in (drawn.colorAt(x: Int(x * scale), y: y)?.brightnessComponent ?? 0) > 0.5 }
            let rows = (0..<drawn.pixelsHigh).filter { y in stride(from: 1, to: width, by: 1).contains { lit($0, y) } }
            let right = rows.contains { lit(width - 2, $0) }
            let left = rows.allSatisfy { lit(1, $0) }
            let lines = Int((CGFloat(rows.count) / scale / 10).rounded())
            let stands = left && (together ? lines == 1 && right : lines == 3 && !right)
            Log.write("self test: look \(stands ? "ok" : "FAIL") the choices of a stage at \(Int(width)): lines \(lines), left \(left), right \(right)")
        }
    }

    private static func picture(_ host: TerminalHost, _ folder: String, _ name: String) async {
        try? await Task.sleep(for: .seconds(0.8))
        guard let view = host.window?.contentView else { return Log.write("self test: look FAIL no window for \(name)") }
        write(view, folder, name)
    }

    private static func write(_ view: NSView, _ folder: String, _ name: String) {
        guard let drawn = view.bitmapImageRepForCachingDisplay(in: view.bounds) else {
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
