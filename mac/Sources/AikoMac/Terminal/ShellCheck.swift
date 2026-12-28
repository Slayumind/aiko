import AikoKit
import AppKit

/// --try-shell: a real command line of the person's shell with the marks of Aiko, driven through
/// the editor. It checks the blocks, the exit code, the fold of a long output, the search, Copy and
/// the real terminal for a full-screen program. Explain and the proposed command ask the model, so
/// they are not run here. Nothing is saved.
@MainActor
enum ShellCheck {
    static func run(_ host: TerminalHost) {
        let folder = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-shell")
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        try? "lantern\n".write(toFile: (folder as NSString).appendingPathComponent("note.txt"), atomically: true, encoding: .utf8)
        host.show()
        guard let id = host.startForCheck(in: folder, kind: .shell) else {
            NSApp.terminate(nil)
            return
        }

        Task { @MainActor in
            guard let pane = host.shells[id] else {
                check("the shell has the marks of Aiko", false, ShellLaunch.find().name)
                finish(host)
                return
            }
            let editor = host.editor
            let blocks = pane.blocks
            @MainActor func run(_ command: String) async {
                editor.setText(command, caret: (command as NSString).length)
                _ = editor.press(36, [])
                _ = await until(10) { ShellBlocks.of(pane.screen).last.map { $0.command == command && !$0.running } == true }
            }
            _ = await until(10) { pane.screen.marks.contains { $0.kind == "A" } }
            check("the shell starts with the marks of Aiko", pane.screen.marks.contains { $0.kind == "B" })

            await run("echo one")
            await run("false")
            await run("seq 1 100")
            let all = ShellBlocks.of(pane.screen)
            check("each command is a block", all.count == 3 && blocks.blockCountForCheck == 3, "\(all.count) blocks")
            check("a failed command has its exit code", all.count > 1 && all[1].failed && all[1].exitCode == 1)
            check("the blocks stand in place of the terminal", !blocks.isHidden && (host.openTerminal()?.alphaValue ?? 1) == 0)
            // echo: command, one line, gap; false: command, gap; seq: command, 20 lines, "more", gap.
            check("a long output folds to its first lines", blocks.rowsForCheck == 3 + 2 + (1 + 20 + 1 + 1),
                  "\(blocks.rowsForCheck) rows")

            _ = host.openFind()
            pane.find.searchForCheck("one")
            check("Cmd+Shift+F finds in the output", !pane.find.isHidden && blocks.matchesForCheck == 1, pane.find.countForCheck)
            pane.find.close()
            check("Esc of the search gives the room back", pane.find.isHidden)

            blocks.pressForCheck(0, Strings.shellCopy)
            check("Copy takes the output of the block", NSPasteboard.general.string(forType: .string)?.contains("one") == true)

            editor.setText("less note.txt", caret: 13)
            _ = editor.press(36, [])
            let full = await until(5) { pane.screen.fullScreen && blocks.isHidden }
            check("a full-screen program shows the real terminal", full && (host.openTerminal()?.alphaValue ?? 0) == 1)

            // Every key and click is the program's: less ends with q, and vim writes a word after Esc.
            @MainActor func program() -> Bool {
                pane.screen.fullScreen && editor.isHidden && host.openTerminal().map { host.window?.firstResponder === $0 } == true
            }
            @MainActor func typing() -> Bool { !pane.screen.fullScreen && !blocks.isHidden && !editor.isHidden && editor.hasKeys }
            @MainActor func press(_ letters: String, code: UInt16 = 0) {
                guard let window = host.window, let event = NSEvent.keyEvent(
                    with: .keyDown, location: .zero, modifierFlags: [], timestamp: 0, windowNumber: window.windowNumber, context: nil,
                    characters: letters, charactersIgnoringModifiers: letters, isARepeat: false, keyCode: code) else { return }
                window.sendEvent(event)
            }
            check("less has the keyboard and no editor under it", await until(3) { program() })
            let verbs = host.state.keys.map(\.pair.verb)
            check("the keys line has no pair of the editor",
                  !verbs.contains(Strings.keysAskCommand) && !verbs.contains(Strings.keysFindInOutput) && !verbs.contains(Strings.keysRename))
            (host.openTerminal() as? AikoTerminalView)?.clicked?()
            try? await Task.sleep(for: .milliseconds(300))
            check("a click in less leaves the keyboard with it", program())
            host.openSettings(at: .general)
            if let session = host.model.sessionId { host.openSession(session) }
            check("the sign of the session closes the settings, and less has the keyboard again", await until(3) { program() })
            press("q", code: 12)
            check("q ends less, and the blocks and the editor are back", await until(5) { typing() })

            let note = URL(fileURLWithPath: folder).appendingPathComponent("note.txt")
            editor.setText("vim note.txt", caret: 12)
            _ = editor.press(36, [])
            check("vim has the keyboard and no editor under it", await until(5) { program() })
            try? await Task.sleep(for: .seconds(1))
            for letter in "ilamp " { press(String(letter)) }
            press("\u{1b}", code: 53)
            try? await Task.sleep(for: .milliseconds(1200))
            for letter in ":wq" { press(String(letter)) }
            press("\r", code: 36)
            check("Esc and :wq end vim, and the editor is back", await until(5) { typing() })
            let first = (try? String(contentsOf: note, encoding: .utf8))?.split(separator: "\n").first.map(String.init) ?? ""
            check("the word typed in vim is in the file", first.hasPrefix("lamp "), first)

            // A command that prints fast for a while: the main thread still answers at once, and
            // the rows are counted a bounded number of times a second.
            let refreshesBefore = blocks.refreshesForCheck
            var delays: [Double] = []
            let started = Date()
            editor.setText("seq 1 200000", caret: 12)
            _ = editor.press(36, [])
            while Date().timeIntervalSince(started) < 6 {
                let asked = Date()
                await withCheckedContinuation { (done: CheckedContinuation<Void, Never>) in
                    DispatchQueue.main.async { done.resume() }
                }
                delays.append(Date().timeIntervalSince(asked) * 1000)
                try? await Task.sleep(nanoseconds: 30_000_000)
            }
            delays.sort()
            let perSecond = Double(blocks.refreshesForCheck - refreshesBefore) / Date().timeIntervalSince(started)
            let keyWait = delays[Int(Double(delays.count) * 0.95)]
            check("keys come through while a command prints fast", keyWait < 50,
                  String(format: "95th %.0f ms, worst %.0f ms", keyWait, delays.last ?? 0))
            check("the rows are counted at most 20 times a second while it prints", perSecond <= 20.5,
                  String(format: "%.1f a second", perSecond))

            host.closeSession(id)
            finish(host)
        }
    }

    private static func finish(_ host: TerminalHost) {
        host.closeForCheck()
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { NSApp.terminate(nil) }
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: shell \(ok ? "ok" : "FAIL") \(what)\(seen.isEmpty ? "" : " [\(seen)]")")
    }

    private static func until(_ seconds: Double, _ done: @MainActor () -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            try? await Task.sleep(for: .milliseconds(100))
        }
        return done()
    }
}
