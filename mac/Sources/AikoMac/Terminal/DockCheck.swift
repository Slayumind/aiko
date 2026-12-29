import AikoKit
import AppKit

/// The self test door of the Dock icon, `--try-dock`: the window opens, the Dock takes the picture,
/// a face comes and goes, and the window closes. It says how many pictures the Dock was given.
///
/// `--try-dock working` holds one look for a snapshot, AIKO_TRY_SECONDS long: the name of a face, or
/// badge, the number of two sessions that wait.
@MainActor
enum DockCheck {
    static func run(_ shell: AikoShell, _ look: String?) {
        let dock = shell.dockForCheck
        shell.holdTerminalStillForCheck()
        shell.terminal.show()

        if let look {
            if let face = AikoFace.allCases.first(where: { "\($0)" == look }) { shell.showFaceForCheck(face) }
            if look == "badge" { dock.badge = SessionBadge(kind: .waiting, count: 2) }
            let seconds = Double(ProcessInfo.processInfo.environment["AIKO_TRY_SECONDS"] ?? "") ?? 8
            Log.write("self test: the Dock icon holds \(look) for \(seconds) s")
            after(seconds) { NSApp.terminate(nil) }
            return
        }

        after(1) {
            let first = dock.picturesForCheck
            dock.show()
            check("the Dock took one picture, and the same look gives no new one",
                  first == 1 && dock.picturesForCheck == 1, "\(dock.picturesForCheck)")
            dock.badge = SessionBadge(kind: .waiting, count: 2)
            check("sessions that wait give a new picture", dock.picturesForCheck == 2, "\(dock.picturesForCheck)")
            shell.showFaceForCheck(.working)
        }

        after(2) {
            let given = dock.picturesForCheck - 2
            check("the face came in a few pictures", (4...14).contains(given), "\(given)")
            shell.showFaceForCheck(.fresh)
        }

        after(3) {
            let given = dock.picturesForCheck
            shell.terminal.closeForCheck()
            check("the closed window gives the icon file back", !dock.isShown, "\(given) pictures in all")
        }

        after(3.5) { NSApp.terminate(nil) }
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String) {
        Log.write("self test: \(ok ? "ok" : "FAILED"): \(what) (\(seen))")
    }

    private static func after(_ seconds: Double, _ step: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds) { step() }
    }
}
