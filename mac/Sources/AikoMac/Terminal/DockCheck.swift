import AikoKit
import AppKit

/// The self test door of the Dock icon, `--try-dock`: the window opens, the Dock takes the picture,
/// a face comes and goes, and the window closes. It says how many pictures the Dock was given.
///
/// `--try-dock near` holds one look for a snapshot, AIKO_TRY_SECONDS long: plain, near, close, full,
/// none, one, face or badge, the number of two sessions that wait.
@MainActor
enum DockCheck {
    static func run(_ shell: AikoShell, _ look: String?) {
        let dock = shell.dockForCheck
        dock.rows = { rows(look ?? "plain") }
        shell.holdTerminalStillForCheck()
        shell.terminal.show()

        if let look {
            if look == "face" { shell.showFaceForCheck(.working) }
            if look == "badge" { dock.badge = SessionBadge(kind: .waiting, count: 2) }
            let seconds = Double(ProcessInfo.processInfo.environment["AIKO_TRY_SECONDS"] ?? "") ?? 8
            Log.write("self test: the Dock icon holds \(look) for \(seconds) s")
            after(seconds) { NSApp.terminate(nil) }
            return
        }

        after(1) {
            let first = dock.picturesForCheck
            dock.update()
            check("the Dock took one picture, and the same numbers give no new one",
                  first == 1 && dock.picturesForCheck == 1, "\(dock.picturesForCheck)")
            dock.rows = { rows("near") }
            dock.update()
            check("a new number gives a new picture", dock.picturesForCheck == 2, "\(dock.picturesForCheck)")
            dock.badge = SessionBadge(kind: .waiting, count: 2)
            check("sessions that wait give a new picture", dock.picturesForCheck == 3, "\(dock.picturesForCheck)")
            shell.showFaceForCheck(.working)
        }

        after(2) {
            let given = dock.picturesForCheck - 3
            check("the face came in a few pictures", (4...14).contains(given), "\(given)")
            shell.showFaceForCheck(nil)
        }

        after(3) {
            let given = dock.picturesForCheck
            shell.terminal.closeForCheck()
            check("the closed window gives the icon file back", !dock.isShown, "\(given) pictures in all")
        }

        after(3.5) { NSApp.terminate(nil) }
    }

    private static func rows(_ look: String) -> (ring: CardRow?, dot: CardRow?) {
        switch look {
        case "none": (nil, nil)
        case "one": (row(42, .normal), nil)
        case "near": (row(78, .caution), row(30, .normal))
        case "close": (row(93, .critical), row(78, .caution))
        case "full": (row(100, .critical), row(93, .critical))
        default: (row(42, .normal), row(30, .normal))
        }
    }

    private static func row(_ percent: Int, _ tone: LimitTone) -> CardRow {
        CardRow(
            kind: .fiveHour, percent: percent, tone: tone, isReset: false,
            countdown: ResetCountdown(isReset: false, days: 0, hours: 2, minutes: 0, unit: .hoursAndMinutes),
            pace: PaceEstimate(verdict: .unknown, timeLeft: 0))
    }

    private static func check(_ what: String, _ ok: Bool, _ seen: String) {
        Log.write("self test: \(ok ? "ok" : "FAILED"): \(what) (\(seen))")
    }

    private static func after(_ seconds: Double, _ step: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds) { step() }
    }
}
