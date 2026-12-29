import AikoKit
import AppKit

/// --try-stopped: a program that ends by itself. A command line leaves the list; Claude Code stays
/// with the bar in place of the editor, Enter on the bar starts it again. Claude Code starts in the
/// folder of --try-editor, which that check trusted; nothing goes to the model, nothing is saved.
@MainActor
enum StoppedCheck {
    static func run(_ host: TerminalHost) {
        let folder = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-editor")
        try? FileManager.default.createDirectory(atPath: folder, withIntermediateDirectories: true)
        host.show()

        Task { @MainActor in
            let shell = host.startForCheck(in: folder, kind: .shell)
            try? await Task.sleep(for: .seconds(1.5))
            host.openTerminal()?.send(txt: "exit\r")
            // A closed session stays in terminal.json marked closed; the list shows only the open ones.
            let gone = await until(5) { shell.map { host.sessions.find($0)?.closed ?? true } ?? false }
            check("a command line that ends leaves the list", gone)

            guard ClaudeLauncher.findClaude() != nil, let id = host.startForCheck(in: folder, kind: .agent) else {
                Log.write("self test: stopped SKIP Claude Code: it is not installed")
                finish(host)
                return
            }
            let ready = await until(30) { ClaudeScreen.ready(host.screenForCheck) }
            check("Claude Code is ready", ready)
            // Its limit counts only while it runs (D-675).
            let place = host.sessions.find(id)?.environment ?? ""
            check("a session that runs makes its agent count", host.agentLimits.runsHere?(place, AgentCatalog.claudeId) == true)
            host.openTerminal()?.send(txt: "\u{03}")
            try? await Task.sleep(for: .milliseconds(400))
            host.openTerminal()?.send(txt: "\u{03}")
            let stopped = await until(5) { host.stopped }
            check("Claude Code that ends shows the bar in place of the editor",
                  stopped && host.editor.isHidden && host.live(id)?.activity == .exited && host.sessions.find(id) != nil)
            check("a session that ended does not", host.agentLimits.runsHere?(place, AgentCatalog.claudeId) == false)
            check("Enter is the key of the bar", host.state.mainActions.map(\.pair.key) == ["Enter"])
            await stress(host)

            host.state.mainActions.first?.run()
            let back = await until(30) { !host.stopped && ClaudeScreen.ready(host.screenForCheck) }
            check("Continue starts Claude Code again in the same session", back && host.live(id)?.activity != .exited)

            host.openTerminal()?.send(txt: "\u{03}")
            try? await Task.sleep(for: .milliseconds(400))
            host.openTerminal()?.send(txt: "\u{03}")
            try? await Task.sleep(for: .milliseconds(500))
            host.closeSession(id)
            finish(host)
        }
    }

    /// The bar once looped the layout of the window to a crash (15.11). With the bar on screen the
    /// window goes through narrow and wide at every step of the zoom; living to the end is the check.
    private static func stress(_ host: TerminalHost) async {
        guard let window = host.window else { return }
        let start = window.frame
        var steps = 0
        for zoom in WindowZoom.steps {
            host.zoomForCheck = CGFloat(WindowZoom.scale(zoom))
            host.applyZoom()
            for width in [WindowPlace.minWidth, 700, 1100, 900, 520] {
                window.setFrame(NSRect(x: start.minX, y: start.minY, width: width, height: start.height), display: true)
                window.layoutIfNeeded()
                steps += 1
                try? await Task.sleep(for: .milliseconds(60))
            }
        }
        window.setFrame(start, display: true)
        host.zoomForCheck = nil
        host.applyZoom()
        check("the bar lives through \(steps) sizes of the window at every zoom", host.stopped)
    }

    private static func finish(_ host: TerminalHost) {
        host.closeForCheck()
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { NSApp.terminate(nil) }
    }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: stopped \(ok ? "ok" : "FAIL") \(what)")
    }

    private static func until(_ seconds: Double, _ done: @MainActor () -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end {
            if done() { return true }
            try? await Task.sleep(for: .milliseconds(150))
        }
        return done()
    }
}
