import AikoKit
import AppKit

/// --try-guard: the question before a command that cannot be undone (D-594), from the hook to the
/// answer, with the real bridge of the bundle and no model. The check gives the bridge what Claude
/// Code gives the hook; the bridge only answers, so no command of the check ever runs. With "hold"
/// the question stays on screen for a picture.
@MainActor
enum GuardCheck {
    private static let yKey: UInt16 = 16
    private static let nKey: UInt16 = 45
    private static let escKey: UInt16 = 53

    static func run(_ host: TerminalHost, hold: Bool) {
        let folder = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-guard")
        let git = (folder as NSString).appendingPathComponent(".git")
        try? FileManager.default.createDirectory(atPath: git, withIntermediateDirectories: true)
        try? "ref: refs/heads/main\n".write(
            toFile: (git as NSString).appendingPathComponent("HEAD"), atomically: true, encoding: .utf8)
        host.show()
        guard let id = host.startForCheck(in: folder, kind: .shell) else {
            NSApp.terminate(nil)
            return
        }

        Task { @MainActor in
            try? await Task.sleep(for: .seconds(1))
            if hold {
                _ = Hook(id, "git push origin main", folder)
                _ = await until(3) { host.state.guardStrip != nil }
                return
            }

            await answers(host, id, folder)
            host.closeSession(id)
            check("a closed session takes its allowance with it", !allowed(id))
            host.closeForCheck()
            try? await Task.sleep(for: .milliseconds(500))
            NSApp.terminate(nil)
        }
    }

    private static func answers(_ host: TerminalHost, _ id: String, _ folder: String) async {
        let plain = Hook(id, "git status", folder)
        check("a command that can be undone is not asked about", await plain.ended() && plain.said.isEmpty && host.state.guardStrip == nil)

        let once = Hook(id, "git push origin main", folder)
        let shown = await until(3) { host.state.guardStrip != nil }
        check("a push is asked about, with the branch", shown, host.state.guardStrip?.place ?? "none")
        check("the session waits while the question stands", host.live(id)?.activity == .waiting, host.live(id)?.line ?? "none")
        try? await Task.sleep(for: .milliseconds(300))
        check("the strip has its room over the keys", (host.guardView?.frame.height ?? 0) > 60, "\(Int(host.guardView?.frame.height ?? 0))")
        check("Y is taken by the question", press(host, yKey))
        check("Y allows it once", await once.ended() && once.said.contains("allowed this command once"), once.said)
        check("the question goes", await until(3) { host.state.guardStrip == nil && host.live(id)?.activity != .waiting })
        check("without a question Y goes to the terminal", !press(host, yKey))

        let refused = Hook(id, "rm -rf build", folder)
        _ = await until(3) { host.state.guardStrip != nil }
        check("Esc gives the keys back and the question stays", press(host, escKey) && !press(host, nKey) && host.state.guardStrip != nil)
        host.guardAsks.answer(id, allow: false)
        check("a refusal stops the command", await refused.ended() && refused.said.contains("\"deny\""), refused.said)

        let session = Hook(id, "git push", folder)
        _ = await until(3) { host.state.guardStrip != nil }
        check("Cmd+Y allows the kind for the session", press(host, yKey, command: true))
        check("the hook hears it", await session.ended() && session.said.contains("for this session"), session.said)
        let next = Hook(id, "git push --force", folder)
        check("the next push runs without a question", await next.ended() && next.said.contains("for this session"), next.said)

        let other = Hook(id, "git reset --hard", folder)
        check("another kind is still asked about", await until(3) { host.state.guardStrip?.ask.kind == .resetHard })
        check("N refuses", press(host, nKey))
        check("and the command does not run", await other.ended() && other.said.contains("\"deny\""), other.said)
    }

    private static func allowed(_ id: String) -> Bool {
        guard let file = GuardAsk.allowFile(id) else { return false }
        return FileManager.default.fileExists(atPath: (Store.folders.permissionsFolder as NSString).appendingPathComponent(file))
    }

    /// A key as the window gets it, before the terminal sees it.
    private static func press(_ host: TerminalHost, _ keyCode: UInt16, command: Bool = false) -> Bool {
        NSEvent.keyEvent(
            with: .keyDown, location: .zero, modifierFlags: command ? .command : [], timestamp: 0,
            windowNumber: host.window?.windowNumber ?? 0, context: nil, characters: "", charactersIgnoringModifiers: "",
            isARepeat: false, keyCode: keyCode).map(host.guardKey) ?? false
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: guard \(ok ? "ok" : "FAIL") \(what)\(ok || seen.isEmpty ? "" : " [\(seen)]")")
    }

    private static func until(_ seconds: Double, _ done: @MainActor () -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            try? await Task.sleep(for: .milliseconds(50))
        }
        return done()
    }

    /// Asks about a command and leaves the question on the screen, for --try-site.
    static func ask(_ id: String, _ command: String, _ folder: String) {
        _ = Hook(id, command, folder)
    }

    /// The bridge of the bundle, run as Claude Code runs the hook before a command.
    @MainActor
    private final class Hook {
        private let process = Process()
        private let output = Pipe()
        private(set) var said = ""

        init(_ session: String, _ command: String, _ folder: String) {
            let call = JsonNode.object(JsonObject([
                ("tool_name", .string("Bash")),
                ("tool_input", .object(JsonObject([("command", .string(command))]))),
                ("cwd", .string(folder)),
            ]))
            let input = Pipe()
            process.executableURL = URL(fileURLWithPath: BridgePath.current() ?? "/usr/bin/false")
            process.arguments = [GuardHook.argument]
            process.environment = [TerminalEvent.sessionVariable: session, "HOME": NSHomeDirectory()]
            // A check in a home folder of its own asks there, not in the real one.
            if let home = ProcessInfo.processInfo.environment["CFFIXED_USER_HOME"] {
                process.environment?["CFFIXED_USER_HOME"] = home
            }
            process.standardInput = input
            process.standardOutput = output
            try? process.run()
            input.fileHandleForWriting.write(Data(call.toJsonString().utf8))
            try? input.fileHandleForWriting.close()
        }

        /// Whether the hook ended by itself within three seconds; then what it printed is in said.
        func ended() async -> Bool {
            guard await GuardCheck.until(3, { !self.process.isRunning }) else {
                process.terminate()
                return false
            }
            said = String(decoding: output.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
            return process.terminationStatus == 0
        }
    }
}
