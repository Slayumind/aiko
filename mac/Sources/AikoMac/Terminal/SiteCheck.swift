import AikoKit
import AppKit

/// --try-site <plan | agents | guard | spend>: the window held on screen for the pictures of the page
/// of Aiko, the twin of --snapshot-site on Windows. It runs in a home folder of its own
/// (CFFIXED_USER_HOME) with made-up environments, Offices and sessions; AIKO_TRY_SCENE names the folder
/// with scene.json. The program in the terminal is a stand-in that prints a conversation. The frame of
/// the window goes to the log, so the picture of the screen can be cut by it.
@MainActor
enum SiteCheck {
    static func run(_ host: TerminalHost, _ view: String) {
        let variables = ProcessInfo.processInfo.environment
        let scene = variables["AIKO_TRY_SCENE"] ?? ""
        host.changingNothing = true
        host.officeFoldersForCheck = ["office-personal", "office-work"].map { (scene as NSString).appendingPathComponent($0) }
        host.liveForCheck = states((scene as NSString).appendingPathComponent("scene.json"), guarded: view == "guard")
        host.zoomForCheck = 1
        host.show()
        host.applyZoom()
        host.window?.setContentSize(NSSize(width: 1000, height: 620))
        host.window?.center()
        // The first run of the made-up home asks its questions: they are not in the picture. Nor is the
        // pointer: it waits in the corner of the screen and goes back where it was.
        host.closeSettings()
        let pointer = CGEvent(source: nil)?.location
        CGWarpMouseCursorPosition(CGPoint(x: 0, y: 4000))

        Task { @MainActor in
            switch view {
            case "plan": host.openOffice(at: OfficePlace(.plan))
            case "spend":
                host.openOffice(at: OfficePlace(.dashboard))
                (host.office?.screen as? DashScreen)?.turn(true)
            default:
                host.closeOffice()
                if view == "guard", let id = host.model.sessionId, let folder = host.sessions.find(id)?.folder {
                    GuardCheck.ask(id, "git push origin main", folder)
                }
            }

            try? await Task.sleep(for: .seconds(1.5))
            if let window = host.window, let screen = window.screen {
                let frame = window.frame
                Log.write("self test: site \(view) at \(Int(frame.minX)),\(Int(screen.frame.height - frame.maxY)) "
                    + "\(Int(frame.width))x\(Int(frame.height))")
            }

            try? await Task.sleep(for: .seconds(Double(variables["AIKO_TRY_SECONDS"] ?? "") ?? 6))
            if let pointer { CGWarpMouseCursorPosition(pointer) }
            NSApp.terminate(nil)
        }
    }

    /// What each made-up session does, by its id.
    private static func states(_ file: String, guarded: Bool) -> [String: LiveTerminal] {
        let root = JsonNode.parse((try? String(contentsOfFile: file, encoding: .utf8)) ?? "")?.objectValue
        let rows = (root?["groups"]?.arrayValue ?? []).flatMap { $0["rows"]?.arrayValue ?? [] }
        var states: [String: LiveTerminal] = [:]
        for (at, row) in rows.enumerated() {
            guard let id = row["id"]?.stringValue else { continue }
            // The question of the guard makes the first session wait by itself.
            if guarded, at == 0 { continue }
            let activity: TerminalActivity? = switch row["state"]?.stringValue {
            case "Working": .working
            case "Waiting": .waiting
            case "Done": .done
            default: nil
            }
            guard let activity else { continue }
            var live = LiveTerminal(activity: activity, line: "")
            live.since = Int64(Date().timeIntervalSince1970) - (row["minutes"]?.int64Value ?? 0) * 60
            states[id] = live
        }
        return states
    }
}
