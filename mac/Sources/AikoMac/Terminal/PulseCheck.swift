import AikoKit
import AppKit

/// --try-pulse: what a session does, from the hook to the row, the count and the Dock, with the
/// real bridge of the bundle and no model. The check starts a command line and feeds the bridge the
/// input Claude Code gives a hook, as Claude Code would: in the variable of the session, on stdin.
/// Nothing is saved; the sound is not played.
@MainActor
enum PulseCheck {
    static func run(_ host: TerminalHost, waitingHeard: @escaping @MainActor () -> Int) {
        let folder = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-pulse")
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        check("a check opens no session of the person", ApartHome.on || host.sessions.sessions.isEmpty, "\(host.sessions.sessions.count)")
        host.show()
        guard let id = host.startForCheck(in: folder, kind: .shell) else {
            NSApp.terminate(nil)
            return
        }

        Task { @MainActor in
            check("the hooks file names the bridge of the app", !TerminalEvents.hooksFile().isEmpty)
            try? await Task.sleep(for: .seconds(1))

            hook(id, #"{"hook_event_name":"PreToolUse","tool_name":"Read","tool_input":{"file_path":"/work/office.mjs"}}"#)
            // The line says only what goes on now (D-661): the hook alone is no turn, the title tells it.
            let read = await until(3) { host.lastEvents[id]?.kind == .reading }
            check("a hook of a tool in a session at rest says nothing", read && host.live(id)?.line == "", host.live(id)?.line ?? "none")
            host.titles[id] = ClaudeTitle(working: true, name: "")
            let reading = host.live(id)?.line ?? "none"
            check("while the session works, the hook is the second line of the row", reading.contains("office.mjs"), reading)
            host.titles[id] = nil

            // The window is in front, but another session is open: the count and the sound come.
            host.show()
            hook(id, #"{"hook_event_name":"PermissionRequest","tool_name":"Bash","tool_input":{"command":"npm test"}}"#)
            let waiting = await until(3) { host.live(id)?.activity == .waiting }
            check("a permission prompt makes the session wait", waiting, host.live(id)?.line ?? "none")
            check("the count says one waits, and the icons get 1",
                  host.sessionCounts.waiting == 1 && host.sessionCounts.badge.text == "1", host.sessionCounts.badge.text)
            check("the sound of waiting is due once, or not in a session the person looks at", waitingHeard() <= 1, "\(waitingHeard())")

            host.typed(id)
            check("typing into the session answers it", host.live(id)?.activity != .waiting && host.sessionCounts.waiting == 0)

            host.closeSession(id)
            check("a closed session takes its file of events with it",
                  TerminalEvent.fileName(id).map { !FileManager.default.fileExists(atPath: (Store.folders.terminalEventsFolder as NSString).appendingPathComponent($0)) } ?? false)
            check("no number on the icons once nothing counts", host.sessionCounts.badge == .none)
            host.closeForCheck()
            try? await Task.sleep(for: .milliseconds(500))
            NSApp.terminate(nil)
        }
    }

    /// The bridge of the bundle, run as Claude Code runs a hook of the terminal.
    private static func hook(_ id: String, _ input: String) {
        guard let bridge = BridgePath.current() else { return }
        let process = Process()
        process.executableURL = URL(fileURLWithPath: bridge)
        process.arguments = [TerminalEvent.hookArgument]
        process.environment = ApartHome.hook(id)
        let pipe = Pipe()
        process.standardInput = pipe
        try? process.run()
        pipe.fileHandleForWriting.write(Data(input.utf8))
        try? pipe.fileHandleForWriting.close()
        process.waitUntilExit()
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String = "") {
        Log.write("self test: pulse \(ok ? "ok" : "FAIL") \(what)\(seen.isEmpty ? "" : " [\(seen)]")")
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
